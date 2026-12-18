using PayLink.API.PaymentCore.Application.Abstractions;
using PayLink.Wallet.Contracts;

using WalletFraudChecker =
    PayLink.Wallet.Contracts.IPaymentFraudChecker;

using WalletFeeCalculator =
    PayLink.Wallet.Contracts.IPaymentFeeCalculator;

using WalletGateway =
    PayLink.Wallet.Contracts.IWalletPaymentGateway;

namespace PayLink.API.WalletApi;

public sealed class WalletPaymentCoreBridge :
    PayLink.API.PaymentCore.Application.Abstractions.IPaymentFraudChecker,
    PayLink.API.PaymentCore.Application.Abstractions.IPaymentFeeCalculator,
    PayLink.API.PaymentCore.Application.Abstractions.IWalletPaymentGateway
{
    private readonly WalletFraudChecker _fraud;
    private readonly WalletFeeCalculator _fees;
    private readonly WalletGateway _wallet;

    public WalletPaymentCoreBridge(
        WalletFraudChecker fraud,
        WalletFeeCalculator fees,
        WalletGateway wallet)
    {
        _fraud = fraud;
        _fees = fees;
        _wallet = wallet;
    }

    public async Task<FraudCheckResult> EvaluateAsync(
        Guid customerId,
        Guid serviceId,
        Guid? agentId,
        string paymentReference,
        decimal amount,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = await _fraud.EvaluateAsync(
            new FraudCheckRequest(
                paymentReference,
                customerId,
                agentId,
                serviceId,
                amount));

        return new FraudCheckResult(
            result.Allowed,
            result.ReasonCode);
    }

    public async Task<FeeCalculationResult> CalculateAsync(
        Guid billerId,
        Guid serviceId,
        decimal amount,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = await _fees.CalculateAsync(
            new FeeRequest(
                billerId,
                serviceId,
                amount,
                DateTime.UtcNow));

        return new FeeCalculationResult(
            result.Fee,
            amount + result.Fee);
    }

    public async Task<WalletOperationResult> HoldFundsAsync(
        Guid customerId,
        Guid paymentId,
        decimal amount,
        string currency,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!string.Equals(currency, "EGP",
            StringComparison.OrdinalIgnoreCase))
        {
            return new WalletOperationResult(
                false,
                "UNSUPPORTED_CURRENCY",
                "Only EGP is supported.");
        }

        var walletId = await _wallet.GetWalletIdAsync(customerId);

        if (walletId is null)
        {
            return new WalletOperationResult(
                false,
                "WALLET_NOT_FOUND",
                "Customer wallet was not found.");
        }

        var result = await _wallet.HoldFundsAsync(
            new HoldRequest(
                paymentId.ToString(),
                paymentId.ToString(),
                walletId.Value,
                amount));

        var succeeded = result.Status is
            HoldStatus.Held or HoldStatus.AlreadyHeld;

        return new WalletOperationResult(
            succeeded,
            succeeded ? null : "INSUFFICIENT_FUNDS",
            succeeded ? null : "Wallet has insufficient funds.");
    }

    public async Task<WalletOperationResult> ReleaseFundsAsync(
        Guid paymentId,
        string reason,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = await _wallet.ReleaseHoldAsync(
            new ReleaseRequest(
                paymentId.ToString(),
                paymentId.ToString(),
                reason));

        var succeeded = result.Status is
            ReleaseStatus.Released or ReleaseStatus.AlreadyReleased;

        return new WalletOperationResult(
            succeeded,
            succeeded ? null : "RELEASE_FAILED",
            succeeded ? null : "Wallet hold could not be released.");
    }

    public async Task<WalletOperationResult> SettleFundsAsync(
        Guid paymentId,
        decimal feeAmount,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = await _wallet.SettleHoldAsync(
            new SettleRequest(
                paymentId.ToString(),
                paymentId.ToString(),
                feeAmount));

        var succeeded = result.Status is
            SettleStatus.Settled or SettleStatus.AlreadySettled;

        return new WalletOperationResult(
            succeeded,
            succeeded ? null : "SETTLEMENT_FAILED",
            succeeded ? null : "Wallet settlement failed.");
    }
}
