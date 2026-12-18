namespace PayLink.API.PaymentCore.Application.Abstractions;

public interface IPaymentFraudChecker
{
    Task<FraudCheckResult> EvaluateAsync(
        Guid customerId,
        Guid serviceId,
        Guid? agentId,
        string paymentReference,
        decimal amount,
        CancellationToken cancellationToken = default);

    Task<FraudCheckResult> EvaluateAsync(
        Guid customerId, Guid serviceId, Guid paymentId, decimal amount,
        CancellationToken cancellationToken = default)
        => EvaluateAsync(customerId, amount, cancellationToken);
}

public sealed record FraudCheckResult(
    bool IsApproved,
    string? Reason = null);

public interface IPaymentFeeCalculator
{
    Task<FeeCalculationResult> CalculateAsync(
        Guid billerId,
        Guid serviceId,
        decimal amount,
        CancellationToken cancellationToken = default);

    Task<FeeCalculationResult> CalculateAsync(
        Guid serviceId, string billerCode, decimal amount,
        CancellationToken cancellationToken = default)
        => CalculateAsync(billerCode, amount, cancellationToken);
}

public sealed record FeeCalculationResult(
    decimal FeeAmount,
    decimal TotalAmount);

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
    IReadOnlyDictionary<string, string> Parameters);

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
