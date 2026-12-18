namespace PayLink.API.PaymentCore.Application.Abstractions;

// Fraud - owned by Teammate B
public interface IPaymentFraudChecker
{
    Task<FraudCheckResult> EvaluateAsync(
        Guid customerId,
        decimal amount,
        CancellationToken cancellationToken = default);

    Task<FraudCheckResult> EvaluateAsync(
        Guid customerId, Guid serviceId, Guid paymentId, decimal amount,
        CancellationToken cancellationToken = default)
        => EvaluateAsync(customerId, amount, cancellationToken);

    Task ReleaseReservationAsync(
        string paymentReference,
        CancellationToken cancellationToken = default)
        => Task.CompletedTask;
}

public record FraudCheckResult(
    bool IsApproved,
    string? Reason = null);

// Fees - owned by Teammate B
public interface IPaymentFeeCalculator
{
    Task<FeeCalculationResult> CalculateAsync(
        string billerCode,
        decimal amount,
        CancellationToken cancellationToken = default);

    Task<FeeCalculationResult> CalculateAsync(
        Guid serviceId, string billerCode, decimal amount,
        CancellationToken cancellationToken = default)
        => CalculateAsync(billerCode, amount, cancellationToken);
}

public record FeeCalculationResult(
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
        CancellationToken cancellationToken = default);

    Task<WalletOperationResult> SettleFundsAsync(
        Guid paymentId,
        CancellationToken cancellationToken = default);
}

public record WalletOperationResult(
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

public record BillerPaymentRequest(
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

public record BillerPaymentResult(
    BillerPaymentStatus Status,
    string? BillerReference = null,
    string? RefusalReason = null);
