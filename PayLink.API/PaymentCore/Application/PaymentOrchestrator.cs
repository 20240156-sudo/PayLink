using System.Text.Json;
using PayLink.API.PaymentCore.Application.Abstractions;
using PayLink.API.PaymentCore.Application.Contracts;
using PayLink.API.PaymentCore.Application.Idempotency;
using PayLink.API.PaymentCore.Application.Validation;
using PayLink.API.PaymentCore.Domain;
using PayLink.API.Notifications;
using PayLink.API.PaymentCore.Infrastructure;
using PayLink.API.PaymentCore.Infrastructure.Integration;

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
    private readonly UnknownPaymentReconciliationQueue? _reconciliationQueue;

    public PaymentOrchestrator(
        IPaymentRepository repository,
        IdempotencyService idempotency,
        IPaymentFraudChecker fraudChecker,
        IPaymentFeeCalculator feeCalculator,
        IWalletPaymentGateway wallet,
        IBillerGateway biller,
        IPaymentEventPublisher eventPublisher,
        UnknownPaymentReconciliationQueue? reconciliationQueue = null)
    {
        _repository = repository;
        _idempotency = idempotency;
        _fraudChecker = fraudChecker;
        _feeCalculator = feeCalculator;
        _wallet = wallet;
        _biller = biller;
        _eventPublisher = eventPublisher;
        _reconciliationQueue = reconciliationQueue;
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

        // Resolve the catalog service and real Part-C adapter before reserving money.
        try
        {
            await _biller.ValidateAsync(request.BillerCode, request.BillerParameters, cancellationToken);
        }
        catch (Exception)
        {
            await AbandonKeyAsync(idempotencyKey, request);
            return Failure(new PaymentError("BILLER_NOT_CONFIGURED", "The biller or its required subscriber parameters are not configured."));
        }

        // 3. Fraud and fee checks.
        FraudCheckResult fraud;
        FeeCalculationResult fees;

        try
        {
            fraud = await _fraudChecker.EvaluateAsync(
                request.CustomerId,
                idempotencyKey,
                request.BillerCode,
                request.Amount,
                request.BillerParameters,
                cancellationToken);

            if (!fraud.IsApproved)
            {
                await AbandonKeyAsync(idempotencyKey, request);

                return Failure(new PaymentError(
                    "FRAUD_REJECTED",
                    fraud.Reason ?? "Payment rejected by fraud check."));
            }

            fees = await _feeCalculator.CalculateAsync(
                request.BillerCode,
                request.Amount,
                request.BillerParameters,
                cancellationToken);

            if (fees.FeeAmount < 0 || fees.TotalAmount < request.Amount ||
                fees.TotalAmount != request.Amount + fees.FeeAmount)
            {
                await _fraudChecker.ReleaseReservationAsync(idempotencyKey, CancellationToken.None);
                await AbandonKeyAsync(idempotencyKey, request);

                return Failure(new PaymentError(
                    "INVALID_FEE_CALCULATION",
                    "The fee calculation returned invalid values."));
            }
        }
        catch (OperationCanceledException)
        {
            await _fraudChecker.ReleaseReservationAsync(idempotencyKey, CancellationToken.None);
            await AbandonKeyAsync(idempotencyKey, request);
            throw;
        }
        catch (Exception)
        {
            await _fraudChecker.ReleaseReservationAsync(idempotencyKey, CancellationToken.None);
            await AbandonKeyAsync(idempotencyKey, request);

            return Failure(new PaymentError(
                "PRE_PAYMENT_PROCESSING_ERROR",
                "Payment validation services are temporarily unavailable."));
        }

        // 4. Create and persist payment.
        var payment = new Payment(
            request.Amount,
            request.Currency,
            request.CustomerId,
            fees.FeeAmount,
            request.CustomerContact,
            request.BillerCode,
            idempotencyKey);

        await _repository.AddAsync(payment, cancellationToken);
        await _idempotency.AttachPaymentAsync(idempotencyKey, payment.Id, CancellationToken.None);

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
            // Hold may have succeeded remotely.
            // Keep the payment for reconciliation.
            payment.TransitionTo(PaymentStatus.Unknown);

            await SaveCriticalStateAsync(payment);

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
            await _fraudChecker.ReleaseReservationAsync(idempotencyKey, CancellationToken.None);
            payment.TransitionTo(PaymentStatus.Rejected);

            await SaveCriticalStateAsync(payment);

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

        await SaveCriticalStateAsync(payment);

        // 7. Send payment to biller.
        payment.TransitionTo(PaymentStatus.SentToBiller);
        payment.MarkBillerSubmitted();

        await SaveCriticalStateAsync(payment);

        BillerPaymentResult billerResult;

        try
        {
            billerResult = await _biller.PayAsync(
                new BillerPaymentRequest(
                    payment.Id,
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

            await SaveCriticalStateAsync(payment);

            _reconciliationQueue?.Enqueue(request.BillerCode, payment.Id.ToString("D"));
            var unknownResult = Failure(
                new PaymentError(
                    "BILLER_UNKNOWN",
                    "Biller outcome is unknown. Funds remain held; status reconciliation has been queued."),
                payment);

            await CompleteIdempotencyAsync(
                idempotencyKey,
                request,
                payment,
                unknownResult);

            return unknownResult;
        }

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
                            payment.FeeAmount,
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
                        _reconciliationQueue?.Enqueue(request.BillerCode, payment.Id.ToString("D"));

                        await SaveCriticalStateAsync(payment);

                        result = Failure(
                            new PaymentError(
                                "SETTLEMENT_UNKNOWN",
                                "Biller completed payment, but wallet settlement "
                                + "could not be confirmed. Reconciliation is required."),
                            payment);

                        break;
                    }

                    payment.TransitionTo(PaymentStatus.Completed);

                    await SaveCriticalStateAsync(payment);

                    result = Success(payment);
                    break;
                }

            case BillerPaymentStatus.Refused:
                {
                    // Keep the payment recoverable as Unknown until the wallet confirms release.
                    payment.TransitionTo(PaymentStatus.Unknown);
                    await SaveCriticalStateAsync(payment);

                    WalletOperationResult release;
                    try
                    {
                        release = await _wallet.ReleaseFundsAsync(payment.Id, CancellationToken.None);
                    }
                    catch (Exception)
                    {
                        release = new WalletOperationResult(false, "RELEASE_UNKNOWN", "Fund release could not be confirmed.");
                    }

                    if (release.Succeeded)
                    {
                        await _fraudChecker.ReleaseReservationAsync(idempotencyKey, CancellationToken.None);
                        payment.TransitionTo(PaymentStatus.Failed);
                        payment.TransitionTo(PaymentStatus.Refunded);
                        await SaveCriticalStateAsync(payment);
                    }
                    else
                    {
                        _reconciliationQueue?.Enqueue(request.BillerCode, payment.Id.ToString("D"));
                    }

                    result = Failure(
                        new PaymentError(release.Succeeded ? "BILLER_REFUSED" : "RELEASE_FAILED",
                            release.Succeeded
                                ? billerResult.RefusalReason ?? "Biller refused payment. Funds released."
                                : "Biller refused payment, but fund release could not be confirmed; reconciliation is required."),
                        payment);
                    break;
                }

            case BillerPaymentStatus.Pending:
            case BillerPaymentStatus.Timeout:
            default:
                {
                    payment.TransitionTo(PaymentStatus.Unknown);

                    await SaveCriticalStateAsync(payment);

                    _reconciliationQueue?.Enqueue(request.BillerCode, payment.Id.ToString("D"));
                    result = Failure(
                        new PaymentError(
                            "BILLER_UNKNOWN",
                            "Biller outcome is pending or unknown. Funds remain held; status reconciliation has been queued."),
                        payment);

                    break;
                }
        }

        await CompleteIdempotencyAsync(idempotencyKey, request, payment, result);

        var persistedPayment = await _repository.GetByIdAsync(payment.Id, CancellationToken.None);
        var resolvedConcurrently = persistedPayment is not null && persistedPayment.Status != payment.Status;
        if (persistedPayment is not null)
        {
            payment = persistedPayment;
            if (payment.Status == PaymentStatus.Completed)
                result = Success(payment);
            else if (payment.Status == PaymentStatus.Refunded)
                result = Failure(new PaymentError("BILLER_REFUSED", "Biller refused payment and wallet funds were released."), payment);
        }

        if (!resolvedConcurrently && (payment.Status is PaymentStatus.Completed or PaymentStatus.Refunded))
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

    private async Task SaveCriticalStateAsync(Payment payment)
    {
        // Critical state persistence must not be abandoned
        // because the original HTTP request was cancelled.
        try
        {
            await _repository.UpdateAsync(payment, CancellationToken.None);
        }
        catch (PaymentAlreadyFinalizedException)
        {
            // A biller callback may have finalized the payment while this request was in flight.
            // The persisted final state is reloaded before the response is returned.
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
            ResponseStatusCode = payment.Status switch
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
