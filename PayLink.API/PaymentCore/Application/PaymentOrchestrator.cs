using System.Text.Json;
using PayLink.API.PaymentCore.Application.Abstractions;
using PayLink.API.PaymentCore.Application.Contracts;
using PayLink.API.PaymentCore.Application.Idempotency;
using PayLink.API.PaymentCore.Application.Validation;
using PayLink.API.PaymentCore.Domain;
using PayLink.API.Notifications;

namespace PayLink.API.PaymentCore.Application;

public class PaymentOrchestrator
{
    private readonly IPaymentRepository _repository;
    private readonly IdempotencyService _idempotency;
    private readonly IPaymentFraudChecker _fraudChecker;
    private readonly IPaymentFeeCalculator _feeCalculator;
    private readonly IWalletPaymentGateway _wallet;
    private readonly IBillerGateway _biller;
    private readonly IPaymentEventPublisher _eventPublisher;

    public PaymentOrchestrator(
    IPaymentRepository repository,
    IdempotencyService idempotency,
    IPaymentFraudChecker fraudChecker,
    IPaymentFeeCalculator feeCalculator,
    IWalletPaymentGateway wallet,
    IBillerGateway biller,
    IPaymentEventPublisher eventPublisher)
    {
        _repository = repository;
        _idempotency = idempotency;
        _fraudChecker = fraudChecker;
        _feeCalculator = feeCalculator;
        _wallet = wallet;
        _biller = biller;
        _eventPublisher = eventPublisher;
    }

    public async Task<PaymentOrchestrationResult> CreatePaymentAsync(
        CreatePaymentRequest request,
        string idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        // 1. Validate request.
        PaymentError? validationError =
            CreatePaymentRequestValidator.Validate(request);

        if (validationError is not null)
            return Failure(validationError);

        // 2. Acquire idempotency key.
        IdempotencyClaimResult claim;

        try
        {
            claim = await _idempotency.BeginAsync(
                idempotencyKey,
                request,
                cancellationToken);
        }
        catch (ArgumentException)
        {
            return Failure(new PaymentError(
                "INVALID_IDEMPOTENCY_KEY",
                "The idempotency key is invalid."));
        }

        if (claim.Status == IdempotencyClaimStatus.Conflict)
        {
            return Failure(new PaymentError(
                "IDEMPOTENCY_CONFLICT",
                "The same key was used with a different request."));
        }

        if (claim.Status == IdempotencyClaimStatus.InProgress)
        {
            return Failure(new PaymentError(
                "PAYMENT_IN_PROGRESS",
                "A request with this key is already being processed."));
        }

        if (claim.Status == IdempotencyClaimStatus.Existing &&
            claim.Record is not null)
        {
            if (!claim.Record.IsCompleted)
            {
                return Failure(new PaymentError(
                    "PAYMENT_IN_PROGRESS",
                    "The original request has not completed."));
            }

            PaymentOrchestrationResult? previousResult =
                JsonSerializer.Deserialize<PaymentOrchestrationResult>(
                    claim.Record.ResponseBody);

            return previousResult is not null
                ? previousResult with { IsReplay = true }
                : Failure(new PaymentError(
                    "IDEMPOTENCY_RESPONSE_ERROR",
                    "Could not retrieve the original payment response."));
        }

        // Allocate the payment reference before fraud evaluation so velocity
        // tracking and the eventual persisted payment share the same identity.
        var paymentId = Guid.NewGuid();

        // 3. Fraud and fee checks.
        FraudCheckResult fraud;
        FeeCalculationResult fees;

        try
        {
            fraud = await _fraudChecker.EvaluateAsync(
                request.CustomerId, request.ServiceId, paymentId, request.Amount, cancellationToken);

            if (!fraud.IsApproved)
            {
                await AbandonKeyAsync(idempotencyKey, request);

                return Failure(new PaymentError(
                    "FRAUD_REJECTED",
                    fraud.Reason ?? "Payment rejected by fraud check."));
            }

            fees = await _feeCalculator.CalculateAsync(
                request.ServiceId, request.BillerCode, request.Amount, cancellationToken);

            if (fees.FeeAmount < 0 ||
                fees.TotalAmount != request.Amount + fees.FeeAmount)
            {
                await AbandonKeyAsync(idempotencyKey, request);

                return Failure(new PaymentError(
                    "INVALID_FEE_CALCULATION",
                    "The fee calculation returned invalid values."));
            }
        }
        catch (OperationCanceledException)
        {
            await AbandonKeyAsync(idempotencyKey, request);
            throw;
        }
        catch (Exception)
        {
            await AbandonKeyAsync(idempotencyKey, request);

            return Failure(new PaymentError(
                "PRE_PAYMENT_PROCESSING_ERROR",
                "Payment validation services are temporarily unavailable."));
        }

        // 4. Create and persist payment.
        var payment = new Payment(
            request.CustomerId,
            request.ServiceId,
            request.BillerCode,
            request.Amount,
            fees.FeeAmount,
            fees.TotalAmount,
            request.Currency,
            paymentId);

        await _repository.AddAsync(
            payment,
            cancellationToken);

        // 5. Hold wallet funds.
        WalletOperationResult hold;

        try
        {
            hold = await _wallet.HoldFundsAsync(
                request.CustomerId,
                payment.Id,
                fees.TotalAmount,
                request.Currency,
                cancellationToken);
        }
        catch (Exception)
        {
            // Wallet hold may have succeeded remotely, and brief section 2.5 does not
            // permit Initiated -> Unknown. Keep the payment in Initiated for reconciliation
            // instead of falsely marking it Rejected.
            await SaveCriticalStateAsync(
                payment,
                "SYSTEM",
                "Wallet hold outcome is unknown. Reconciliation required.");

            var unknownHoldResult = Failure(
                new PaymentError(
                    "WALLET_HOLD_UNKNOWN",
                    "Wallet hold outcome is unknown. "
                    + "Payment requires reconciliation."),
                payment);

            await CompleteIdempotencyAsync(
                idempotencyKey,
                request,
                payment,
                unknownHoldResult);

            return unknownHoldResult;
        }

        if (!hold.Succeeded)
        {
            payment.TransitionTo(PaymentStatus.Rejected);

            await SaveCriticalStateAsync(
                payment,
                "SYSTEM",
                hold.ErrorMessage ?? "Could not hold wallet funds.");

            await TryReleaseFraudReservationAsync(payment.Id);

            var rejectedResult = Failure(
                new PaymentError(
                    hold.ErrorCode ?? "INSUFFICIENT_FUNDS",
                    hold.ErrorMessage ?? "Could not hold wallet funds."),
                payment);

            await CompleteIdempotencyAsync(
                idempotencyKey,
                request,
                payment,
                rejectedResult);

            return rejectedResult;
        }

        // 6. Funds successfully held.
        payment.TransitionTo(PaymentStatus.FundsHeld);

        await SaveCriticalStateAsync(
            payment,
            "SYSTEM",
            "Wallet funds held.");

        // 7. Send payment to biller.
        payment.TransitionTo(PaymentStatus.SentToBiller);

        await SaveCriticalStateAsync(
            payment,
            "SYSTEM",
            "Payment sent to biller.");

        BillerPaymentResult billerResult;

        try
        {
            billerResult = await _biller.PayAsync(
                new BillerPaymentRequest(
                    payment.Id,
                    request.ServiceId,
                    request.BillerCode,
                    request.Amount,
                    request.Currency,
                    request.BillerParameters),
                cancellationToken);
        }
        catch (Exception)
        {
            // Biller may have processed the request.
            // Never release funds when the outcome is unknown.
            payment.TransitionTo(PaymentStatus.Unknown);

            await SaveCriticalStateAsync(
                payment,
                "SYSTEM",
                "Biller call threw an exception; outcome unknown. Funds remain held.");

            var unknownResult = Failure(
                new PaymentError(
                    "BILLER_UNKNOWN",
                    "Biller outcome is unknown. Funds remain held."),
                payment);

            await CompleteIdempotencyAsync(
                idempotencyKey,
                request,
                payment,
                unknownResult);

            return unknownResult;
        }

        // Persist the external reference for reconciliation and support.
        payment.SetBillerReference(billerResult.BillerReference);

        // 8. Handle biller response.
        PaymentOrchestrationResult result;

        switch (billerResult.Status)
        {
            case BillerPaymentStatus.Completed:
                {
                    WalletOperationResult settlement;

                    try
                    {
                        settlement = await _wallet.SettleFundsAsync(
                            payment.Id,
                            cancellationToken);
                    }
                    catch (Exception)
                    {
                        settlement = new WalletOperationResult(
                            false,
                            "SETTLEMENT_UNKNOWN",
                            "Settlement could not be confirmed.");
                    }

                    if (!settlement.Succeeded)
                    {
                        payment.TransitionTo(PaymentStatus.Unknown);

                        await SaveCriticalStateAsync(
                            payment,
                            "SYSTEM",
                            "Biller completed payment, but wallet settlement could not be confirmed.");

                        result = Failure(
                            new PaymentError(
                                "SETTLEMENT_UNKNOWN",
                                "Biller completed payment, but wallet settlement "
                                + "could not be confirmed. Reconciliation is required."),
                            payment);

                        break;
                    }

                    payment.TransitionTo(PaymentStatus.Completed);

                    await SaveCriticalStateAsync(
                        payment,
                        "SYSTEM",
                        "Biller confirmed payment and wallet funds settled.");

                    result = Success(payment);
                    break;
                }

            case BillerPaymentStatus.Refused:
                {
                    var refusalReason = billerResult.RefusalReason
                        ?? "Biller refused payment.";

                    payment.TransitionTo(PaymentStatus.Failed);

                    await SaveCriticalStateAsync(
                        payment,
                        "SYSTEM",
                        refusalReason);

                    await TryReleaseFraudReservationAsync(payment.Id);

                    WalletOperationResult release;

                    try
                    {
                        release = await _wallet.ReleaseFundsAsync(
                            payment.Id,
                            cancellationToken);
                    }
                    catch (Exception)
                    {
                        release = new WalletOperationResult(
                            false,
                            "RELEASE_UNKNOWN",
                            "Fund release could not be confirmed.");
                    }

                    if (release.Succeeded)
                    {
                        payment.TransitionTo(PaymentStatus.Refunded);
                        await SaveCriticalStateAsync(
                            payment,
                            "SYSTEM",
                            "Held wallet funds released after biller refusal.");
                    }
                    else
                    {
                        // Biller refusal is known, but wallet release is not confirmed.
                        // Per design and brief section 2.5, stay in Failed (never Failed -> Unknown)
                        // and do not claim funds were refunded.
                        await SaveCriticalStateAsync(
                            payment,
                            "SYSTEM",
                            "Biller refused payment, but wallet fund release could not be confirmed.");
                    }

                    result = Failure(
                        new PaymentError(
                            release.Succeeded ? "BILLER_REFUSED" : "RELEASE_UNKNOWN",
                            release.Succeeded
                                ? billerResult.RefusalReason
                                    ?? "Biller refused payment. Funds released."
                                : "Biller refused payment, but fund release "
                                    + "could not be confirmed. Funds remain unresolved."),
                        payment);

                    break;
                }

            case BillerPaymentStatus.Pending:
            case BillerPaymentStatus.Timeout:
            default:
                {
                    payment.TransitionTo(PaymentStatus.Unknown);

                    await SaveCriticalStateAsync(
                        payment,
                        "SYSTEM",
                        billerResult.Status == BillerPaymentStatus.Timeout
                            ? "Biller timed out; outcome unknown. Funds remain held."
                            : "Biller outcome is pending or unknown. Funds remain held.");

                    result = Failure(
                        new PaymentError(
                            "BILLER_UNKNOWN",
                            "Biller outcome is pending or unknown. "
                            + "Funds remain held."),
                        payment);

                    break;
                }
        }

        await CompleteIdempotencyAsync(
    idempotencyKey,
    request,
    payment,
    result);

        if (payment.Status is PaymentStatus.Completed or PaymentStatus.Failed or PaymentStatus.Refunded)
        {
            var outcome = payment.Status == PaymentStatus.Completed
                ? PaymentOutcome.Completed
                : PaymentOutcome.Failed;

            var reason = payment.Status == PaymentStatus.Refunded
                ? billerResult.RefusalReason ?? "Biller refused payment."
                : null;

            try
            {
                await _eventPublisher.PublishAsync(
                    new PaymentFinished(
                        payment.Id.ToString(),
                        request.CustomerContact,
                        outcome,
                        reason),
                    CancellationToken.None);
            }
            catch (Exception)
            {
                // Notification failure must not change the payment result.
            }
        }

        return result;
    }

    private async Task SaveCriticalStateAsync(
        Payment payment,
        string changedBy = "SYSTEM",
        string? reason = null)
    {
        // Critical state persistence must not be abandoned
        // because the original HTTP request was cancelled.
        await _repository.UpdateAsync(
            payment,
            changedBy,
            reason,
            CancellationToken.None);
    }

    private async Task TryReleaseFraudReservationAsync(Guid paymentId)
    {
        try
        {
            await _fraudChecker.ReleaseReservationAsync(
                paymentId.ToString("N"),
                CancellationToken.None);
        }
        catch (Exception)
        {
            // Daily-limit reservation release is best-effort and must not override
            // the recorded payment outcome.
        }
    }

    private async Task AbandonKeyAsync(
        string key,
        CreatePaymentRequest request)
    {
        await _idempotency.AbandonAsync(
            key,
            request,
            CancellationToken.None);
    }

    private async Task CompleteIdempotencyAsync(
        string key,
        CreatePaymentRequest request,
        Payment payment,
        PaymentOrchestrationResult result)
    {
        var record = new IdempotencyRecord
        {
            Key = key,
            RequestHash = RequestFingerprint.Create(request),
            PaymentId = payment.Id,
            ResponseStatusCode = result.Error?.Code == "WALLET_HOLD_UNKNOWN"
                ? 202
                : payment.Status switch
                {
                    PaymentStatus.Unknown => 202,
                    PaymentStatus.Rejected or PaymentStatus.Refunded => 422,
                    PaymentStatus.Failed => 422,
                    _ => result.Succeeded ? 200 : 400
                },
            ResponseBody = JsonSerializer.Serialize(result),
            IsCompleted = true
        };

        await _idempotency.CompleteAsync(
            key,
            record,
            CancellationToken.None);
    }

    private static PaymentOrchestrationResult Success(
        Payment payment)
    {
        return new PaymentOrchestrationResult(
            true,
            ToResponse(payment),
            null);
    }

    private static PaymentOrchestrationResult Failure(
        PaymentError error,
        Payment? payment = null)
    {
        return new PaymentOrchestrationResult(
            false,
            payment is null ? null : ToResponse(payment),
            error);
    }

    private static CreatePaymentResponse ToResponse(
        Payment payment)
    {
        return new CreatePaymentResponse(
            payment.Id,
            payment.Status,
            payment.Amount,
            payment.Currency);
    }
}
