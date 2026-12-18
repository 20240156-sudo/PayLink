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
