using PayLink.API.Billers;
using PayLink.API.PaymentCore.Application.Abstractions;
using PayLink.API.PaymentCore.Domain;
using WalletBillerCatalog = PayLink.Wallet.Contracts.IBillerCatalog;
using WalletFraudCheckRequest = PayLink.Wallet.Contracts.FraudCheckRequest;
using WalletFeeRequest = PayLink.Wallet.Contracts.FeeRequest;
using WalletHoldRequest = PayLink.Wallet.Contracts.HoldRequest;
using WalletHoldStatus = PayLink.Wallet.Contracts.HoldStatus;
using WalletReleaseRequest = PayLink.Wallet.Contracts.ReleaseRequest;
using WalletReleaseStatus = PayLink.Wallet.Contracts.ReleaseStatus;
using WalletSettleRequest = PayLink.Wallet.Contracts.SettleRequest;
using WalletSettleStatus = PayLink.Wallet.Contracts.SettleStatus;
using PaymentBillerRequest = PayLink.API.PaymentCore.Application.Abstractions.BillerPaymentRequest;
using WalletFraudChecker = PayLink.Wallet.Contracts.IPaymentFraudChecker;
using WalletFeeCalculator = PayLink.Wallet.Contracts.IPaymentFeeCalculator;
using WalletGateway = PayLink.Wallet.Contracts.IWalletPaymentGateway;

namespace PayLink.API.PaymentCore.Infrastructure;

public sealed class PaymentCoreFraudAdapter(WalletFraudChecker fraud) : IPaymentFraudChecker
{
    public async Task<FraudCheckResult> EvaluateAsync(Guid customerId, decimal amount, CancellationToken cancellationToken = default)
        => await EvaluateAsync(customerId, Guid.Empty, Guid.NewGuid(), amount, cancellationToken);

    public async Task<FraudCheckResult> EvaluateAsync(Guid customerId, Guid serviceId, Guid paymentId, decimal amount, CancellationToken cancellationToken = default)
    {
        var result = await fraud.EvaluateAsync(new WalletFraudCheckRequest(paymentId.ToString("N"), customerId, null, serviceId, amount));
        return new FraudCheckResult(result.Allowed, result.ReasonCode);
    }

    public Task ReleaseReservationAsync(string paymentReference, CancellationToken cancellationToken = default)
        => fraud.ReleaseReservationAsync(paymentReference);
}

public sealed class PaymentCoreFeeAdapter(
    WalletFeeCalculator fees,
    WalletBillerCatalog catalog,
    BillerAdapterFactory billerFactory) : IPaymentFeeCalculator
{
    public Task<FeeCalculationResult> CalculateAsync(string billerCode, decimal amount, CancellationToken cancellationToken = default)
        => Task.FromException<FeeCalculationResult>(new InvalidOperationException("ServiceId is required for fee calculation."));

    public async Task<FeeCalculationResult> CalculateAsync(Guid serviceId, string billerCode, decimal amount, CancellationToken cancellationToken = default)
    {
        var service = await catalog.GetServiceAsync(serviceId);
        if (service is null || !service.IsActive)
            throw new InvalidOperationException("The requested service does not exist or is inactive.");

        var biller = await catalog.GetBillerAsync(service.BillerId);
        if (biller is null || !biller.IsActive || !string.Equals(biller.Code, billerCode, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("BillerCode does not match the selected active service.");

        // Reject catalog entries without a registered adapter before any funds are held.
        _ = billerFactory.For(billerCode);

        if (amount < service.MinAmount || amount > service.MaxAmount)
            throw new InvalidOperationException($"Amount must be between {service.MinAmount} and {service.MaxAmount}.");

        var result = await fees.CalculateAsync(new WalletFeeRequest(service.BillerId, serviceId, amount, DateTime.UtcNow));
        return new FeeCalculationResult(result.Fee, amount + result.Fee);
    }
}

public sealed class PaymentCoreWalletAdapter(
    WalletGateway wallet,
    IPaymentRepository payments) : IWalletPaymentGateway
{
    public async Task<WalletOperationResult> HoldFundsAsync(Guid customerId, Guid paymentId, decimal amount, string currency, CancellationToken cancellationToken = default)
    {
        var walletId = await wallet.GetWalletIdAsync(customerId);
        if (walletId is null)
            return new WalletOperationResult(false, "WALLET_NOT_FOUND", "Customer wallet was not found.");

        var result = await wallet.HoldFundsAsync(new WalletHoldRequest(paymentId.ToString("N"), paymentId.ToString("N"), walletId.Value, amount));
        return result.Status switch
        {
            WalletHoldStatus.Held or WalletHoldStatus.AlreadyHeld => new WalletOperationResult(true),
            WalletHoldStatus.InsufficientFunds => new WalletOperationResult(false, "INSUFFICIENT_FUNDS", "Wallet balance is insufficient."),
            _ => new WalletOperationResult(false, "WALLET_HOLD_FAILED", "Wallet hold failed.")
        };
    }

    public async Task<WalletOperationResult> ReleaseFundsAsync(Guid paymentId, CancellationToken cancellationToken = default)
    {
        var result = await wallet.ReleaseHoldAsync(new WalletReleaseRequest(paymentId.ToString("N"), paymentId.ToString("N"), "Biller refused payment"));
        return result.Status is WalletReleaseStatus.Released or WalletReleaseStatus.AlreadyReleased
            ? new WalletOperationResult(true)
            : new WalletOperationResult(false, "RELEASE_FAILED", "No held funds were released.");
    }

    public async Task<WalletOperationResult> SettleFundsAsync(Guid paymentId, CancellationToken cancellationToken = default)
    {
        var payment = await payments.GetByIdAsync(paymentId, cancellationToken);
        if (payment is null)
            return new WalletOperationResult(false, "PAYMENT_NOT_FOUND", "Payment record was not found.");

        var result = await wallet.SettleHoldAsync(new WalletSettleRequest(paymentId.ToString("N"), paymentId.ToString("N"), payment.FeeAmount));
        return result.Status is WalletSettleStatus.Settled or WalletSettleStatus.AlreadySettled
            ? new WalletOperationResult(true)
            : new WalletOperationResult(false, "SETTLEMENT_FAILED", "Held funds could not be settled.");
    }
}

public sealed class PaymentCoreBillerAdapter(
    BillerAdapterFactory factory,
    WalletBillerCatalog catalog) : IBillerGateway
{
    public async Task<BillerPaymentResult> PayAsync(
        PaymentBillerRequest request,
        CancellationToken cancellationToken = default)
    {
        var service = await catalog.GetServiceAsync(request.ServiceId);
        if (service is null || !service.IsActive)
        {
            return new BillerPaymentResult(
                BillerPaymentStatus.Refused,
                RefusalReason: "Selected service does not exist or is inactive.");
        }

        var biller = await catalog.GetBillerAsync(service.BillerId);
        if (biller is null ||
            !biller.IsActive ||
            !string.Equals(biller.Code, request.BillerCode, StringComparison.OrdinalIgnoreCase))
        {
            return new BillerPaymentResult(
                BillerPaymentStatus.Refused,
                RefusalReason: "BillerCode does not match the selected active service.");
        }

        var requiredFields = service.RequiredFields
            .Where(field => !string.IsNullOrWhiteSpace(field))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        // Part C currently accepts one subscriber identifier; seeded services each define one.
        if (requiredFields.Length != 1)
        {
            return new BillerPaymentResult(
                BillerPaymentStatus.Refused,
                RefusalReason: "The selected service must define exactly one supported subscriber field.");
        }

        var requiredField = requiredFields[0];
        var subscriber = request.Parameters
            .FirstOrDefault(pair => string.Equals(
                pair.Key, requiredField, StringComparison.OrdinalIgnoreCase))
            .Value;

        if (string.IsNullOrWhiteSpace(subscriber))
        {
            return new BillerPaymentResult(
                BillerPaymentStatus.Refused,
                RefusalReason: $"Required subscriber field '{requiredField}' is missing.");
        }

        var adapter = factory.For(request.BillerCode);
        var result = await adapter.PayAsync(
            new PayLink.API.Billers.BillerPaymentRequest(
                request.PaymentId.ToString("N"),
                subscriber,
                request.Amount),
            cancellationToken);

        return result.Status switch
        {
            BillerResultStatus.Confirmed =>
                new BillerPaymentResult(BillerPaymentStatus.Completed, result.BillerReference, result.Reason),
            BillerResultStatus.Accepted =>
                new BillerPaymentResult(BillerPaymentStatus.Pending, result.BillerReference, result.Reason),
            BillerResultStatus.Refused =>
                new BillerPaymentResult(BillerPaymentStatus.Refused, result.BillerReference, result.Reason),
            _ =>
                new BillerPaymentResult(BillerPaymentStatus.Timeout, result.BillerReference, result.Reason)
        };
    }
}

public sealed class PaymentCorePaymentLookup(
    IServiceScopeFactory scopeFactory) : IPaymentLookup
{
    public async Task<bool> ExistsAsync(string paymentReference, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(paymentReference))
            return false;

        using var scope = scopeFactory.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IPaymentRepository>();
        return await repository.GetByReferenceAsync(paymentReference.Trim(), ct) is not null;
    }
}

public sealed class PaymentCoreBillerOutcomeSink(
    IServiceScopeFactory scopeFactory,
    ILogger<PaymentCoreBillerOutcomeSink> logger) : IBillerOutcomeSink
{
    public async Task OnFinalResultAsync(string paymentReference, BillerResult result, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(paymentReference) || result is null)
            return;

        using var scope = scopeFactory.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IPaymentRepository>();
        var wallet = scope.ServiceProvider.GetRequiredService<IWalletPaymentGateway>();
        var fraud = scope.ServiceProvider.GetRequiredService<IPaymentFraudChecker>();
        var events = scope.ServiceProvider.GetRequiredService<PayLink.API.Notifications.IPaymentEventPublisher>();

        var payment = await repository.GetByReferenceAsync(paymentReference.Trim(), ct);
        if (payment is null)
        {
            logger.LogWarning("Biller outcome ignored for unknown payment reference {Reference}", paymentReference);
            return;
        }

        // Terminal states must never transition again or trigger duplicate money movement.
        if (payment.Status is PaymentStatus.Completed or PaymentStatus.Rejected or PaymentStatus.Refunded)
        {
            logger.LogInformation(
                "Duplicate biller outcome ({BillerStatus}) ignored for terminal payment {PaymentId} in status {Status}",
                result.Status, payment.Id, payment.Status);
            return;
        }

        if (!string.IsNullOrWhiteSpace(result.BillerReference) && string.IsNullOrWhiteSpace(payment.BillerReference))
        {
            payment.SetBillerReference(result.BillerReference);
        }

        const string actor = "BILLER_CALLBACK";

        switch (result.Status)
        {
            case BillerResultStatus.Confirmed:
                if (payment.Status is not (PaymentStatus.SentToBiller or PaymentStatus.Unknown))
                {
                    logger.LogWarning(
                        "Confirmed biller outcome ignored for payment {PaymentId} in status {Status}",
                        payment.Id, payment.Status);
                    return;
                }

                WalletOperationResult settlement;
                try
                {
                    settlement = await wallet.SettleFundsAsync(payment.Id, CancellationToken.None);
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Settlement failed during biller callback for payment {PaymentId}", payment.Id);
                    settlement = new WalletOperationResult(false, "SETTLEMENT_UNKNOWN", "Settlement could not be confirmed.");
                }

                if (!settlement.Succeeded)
                {
                    if (payment.Status == PaymentStatus.SentToBiller)
                        payment.TransitionTo(PaymentStatus.Unknown);

                    await repository.UpdateAsync(
                        payment,
                        actor,
                        "Biller confirmed payment, but wallet settlement could not be confirmed.",
                        CancellationToken.None);
                    return;
                }

                payment.TransitionTo(PaymentStatus.Completed);
                await repository.UpdateAsync(
                    payment,
                    actor,
                    "Biller confirmed payment and wallet funds settled.",
                    CancellationToken.None);

                await PublishSafelyAsync(
                    events,
                    new PayLink.API.Notifications.PaymentFinished(
                        payment.Id.ToString(),
                        string.Empty,
                        PayLink.API.Notifications.PaymentOutcome.Completed));
                break;

            case BillerResultStatus.Refused:
                if (payment.Status is PaymentStatus.SentToBiller or PaymentStatus.Unknown)
                {
                    var refusalReason = result.Reason ?? "Biller refused payment.";
                    payment.TransitionTo(PaymentStatus.Failed);
                    await repository.UpdateAsync(payment, actor, refusalReason, CancellationToken.None);

                    try
                    {
                        await fraud.ReleaseReservationAsync(payment.Id.ToString("N"), CancellationToken.None);
                    }
                    catch (Exception ex)
                    {
                        logger.LogWarning(ex, "Could not release fraud reservation for payment {PaymentId}", payment.Id);
                    }
                }
                else if (payment.Status != PaymentStatus.Failed)
                {
                    logger.LogWarning(
                        "Refused biller outcome ignored for payment {PaymentId} in status {Status}",
                        payment.Id, payment.Status);
                    return;
                }

                WalletOperationResult release;
                try
                {
                    release = await wallet.ReleaseFundsAsync(payment.Id, CancellationToken.None);
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Fund release failed during biller callback for payment {PaymentId}", payment.Id);
                    release = new WalletOperationResult(false, "RELEASE_UNKNOWN", "Fund release could not be confirmed.");
                }

                if (release.Succeeded)
                {
                    payment.TransitionTo(PaymentStatus.Refunded);
                    await repository.UpdateAsync(
                        payment,
                        actor,
                        "Held wallet funds released after biller refusal.",
                        CancellationToken.None);

                    await PublishSafelyAsync(
                        events,
                        new PayLink.API.Notifications.PaymentFinished(
                            payment.Id.ToString(),
                            string.Empty,
                            PayLink.API.Notifications.PaymentOutcome.Failed,
                            result.Reason ?? "Biller refused payment."));
                }
                else
                {
                    // Per brief section 2.5, Failed stays Failed when release cannot be confirmed.
                    await repository.UpdateAsync(
                        payment,
                        actor,
                        "Biller refused payment, but wallet fund release could not be confirmed.",
                        CancellationToken.None);
                }
                break;

            case BillerResultStatus.Timeout:
                if (payment.Status == PaymentStatus.SentToBiller)
                {
                    payment.TransitionTo(PaymentStatus.Unknown);
                    await repository.UpdateAsync(
                        payment,
                        actor,
                        "Biller callback/re-query timed out; funds remain held.",
                        CancellationToken.None);
                }
                break;

            case BillerResultStatus.Accepted:
            default:
                // Pending outcome: keep current state and held funds.
                break;
        }
    }

    private async Task PublishSafelyAsync(
        PayLink.API.Notifications.IPaymentEventPublisher events,
        PayLink.API.Notifications.PaymentFinished message)
    {
        try
        {
            await events.PublishAsync(message, CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Notification publish failed for payment {Reference}", message.PaymentReference);
        }
    }
}
