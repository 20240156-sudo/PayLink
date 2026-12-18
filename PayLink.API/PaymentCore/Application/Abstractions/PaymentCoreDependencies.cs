
namespace PayLink.API.PaymentCore.Application.Abstractions;

// Fraud - owned by Teammate B
public interface IPaymentFraudChecker
{
    Task<FraudCheckResult> EvaluateAsync(
        Guid customerId,
        Guid serviceId,
        Guid? agentId,
        string paymentReference,
        decimal amount,
        CancellationToken cancellationToken = default);
}

public sealed record FraudCheckResult(
    bool IsApproved,
    string? Reason = null);

// Fees - owned by Teammate B
public interface IPaymentFeeCalculator
{
    Task<FeeCalculationResult> CalculateAsync(
        Guid billerId,
        Guid serviceId,
        decimal amount,
        CancellationToken cancellationToken = default);
}

public sealed record FeeCalculationResult(
    decimal FeeAmount,
    decimal TotalAmount);

// Wallet - owned by Teammate B
public interface IWalletPaymentGateway
{
    Task<WalletOperationResult> HoldFundsAsync(
        Guid customerId,
        Guid paymentId,
        decimal amount,
        string currency,
        CancellationToken cancellationToken = default);

    Task<WalletOperationResult> ReleaseFundsAsync(
        Guid paymentId,
        string reason,
        CancellationToken cancellationToken = default);

    Task<WalletOperationResult> SettleFundsAsync(
        Guid paymentId,
        decimal feeAmount,
        CancellationToken cancellationToken = default);
}

public sealed record WalletOperationResult(
    bool Succeeded,
    string? ErrorCode = null,
    string? ErrorMessage = null);

// Biller - owned by Teammate C
public interface IBillerGateway
{
    Task<BillerPaymentResult> PayAsync(
        BillerPaymentRequest request,
        CancellationToken cancellationToken = default);
}

public sealed record BillerPaymentRequest(
    Guid PaymentId,
    Guid ServiceId,
    string BillerCode,
    decimal Amount,
    string Currency,
    IReadOnlyDictionary<string, string>? Parameters = null);

public enum BillerPaymentStatus
{
    Completed,
    Refused,
    Pending,
    Timeout
}

public sealed record BillerPaymentResult(
    BillerPaymentStatus Status,
    string? BillerReference = null,
    string? RefusalReason = null);
