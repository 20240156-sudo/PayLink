using PayLink.API.PaymentCore.Application.Abstractions;
using PayLink.Wallet.Contracts;

namespace PayLink.API.PaymentCore.Infrastructure.Integration;

public sealed class WalletPaymentGatewayAdapter(PayLink.Wallet.Contracts.IWalletPaymentGateway wallet)
    : IWalletPaymentGateway
{
    public async Task<WalletOperationResult> HoldFundsAsync(Guid customerId, Guid paymentId, decimal amount, string currency, CancellationToken cancellationToken = default)
    {
        if (!string.Equals(currency, "EGP", StringComparison.OrdinalIgnoreCase))
            return new(false, "UNSUPPORTED_WALLET_CURRENCY", "The current wallet ledger supports EGP only.");

        var walletId = await wallet.GetWalletIdAsync(customerId);
        if (walletId is null)
            return new(false, "WALLET_NOT_FOUND", "Customer wallet was not found.");

        var operationId = paymentId.ToString("N");
        var result = await wallet.HoldFundsAsync(new HoldRequest(operationId, paymentId.ToString("D"), walletId.Value, amount));
        return result.Status switch
        {
            HoldStatus.Held or HoldStatus.AlreadyHeld => new(true),
            HoldStatus.InsufficientFunds => new(false, "INSUFFICIENT_FUNDS", "Wallet balance is insufficient."),
            _ => new(false, "WALLET_HOLD_FAILED", "Wallet did not confirm the hold.")
        };
    }

    public async Task<WalletOperationResult> ReleaseFundsAsync(Guid paymentId, CancellationToken cancellationToken = default)
    {
        var reference = paymentId.ToString("D");
        var result = await wallet.ReleaseHoldAsync(new ReleaseRequest(paymentId.ToString("N"), reference, "BILLER_REFUSED"));
        return result.Status switch
        {
            ReleaseStatus.Released or ReleaseStatus.AlreadyReleased => new(true),
            _ => new(false, "RELEASE_NOT_CONFIRMED", "Wallet did not confirm that held funds were released.")
        };
    }

    public async Task<WalletOperationResult> SettleFundsAsync(Guid paymentId, decimal feeAmount, CancellationToken cancellationToken = default)
    {
        var reference = paymentId.ToString("D");
        var result = await wallet.SettleHoldAsync(new SettleRequest(paymentId.ToString("N"), reference, feeAmount));
        return result.Status switch
        {
            SettleStatus.Settled or SettleStatus.AlreadySettled => new(true),
            _ => new(false, "SETTLEMENT_NOT_CONFIRMED", "Wallet did not confirm settlement of the held funds.")
        };
    }
}

public sealed class FraudPaymentCheckerAdapter(
    PayLink.Wallet.Contracts.IPaymentFraudChecker fraud,
    PaymentBillerContextResolver resolver) : IPaymentFraudChecker
{
    public async Task<FraudCheckResult> EvaluateAsync(Guid customerId, string paymentReference, string billerCode, decimal amount,
        IReadOnlyDictionary<string, string> parameters, CancellationToken cancellationToken = default)
    {
        var context = await resolver.ResolveAsync(billerCode, parameters, cancellationToken);
        var result = await fraud.EvaluateAsync(new FraudCheckRequest(paymentReference, customerId, null, context.Service.Id, amount));
        return new FraudCheckResult(result.Allowed, result.ReasonCode);
    }

    public Task ReleaseReservationAsync(string paymentReference, CancellationToken cancellationToken = default) =>
        fraud.ReleaseReservationAsync(paymentReference);
}

public sealed class FeePaymentCalculatorAdapter(
    PayLink.Wallet.Contracts.IPaymentFeeCalculator fees,
    PaymentBillerContextResolver resolver) : IPaymentFeeCalculator
{
    public async Task<FeeCalculationResult> CalculateAsync(string billerCode, decimal amount,
        IReadOnlyDictionary<string, string> parameters, CancellationToken cancellationToken = default)
    {
        var context = await resolver.ResolveAsync(billerCode, parameters, cancellationToken);
        var result = await fees.CalculateAsync(new FeeRequest(context.Biller.Id, context.Service.Id, amount, DateTime.UtcNow));
        return new FeeCalculationResult(result.Fee, amount + result.Fee);
    }
}
