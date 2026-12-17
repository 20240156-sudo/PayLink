namespace PayLink.API.PaymentCore.Application.Abstractions;

// Application-facing ports. Infrastructure adapters translate these contracts to the
// actual contracts owned by PayLink.Wallet (Part B) and PayLink.API.Billers (Part C).
public interface IPaymentFraudChecker
{
    Task<FraudCheckResult> EvaluateAsync(
        Guid customerId,
        string paymentReference,
        string billerCode,
        decimal amount,
        IReadOnlyDictionary<string, string> parameters,
        CancellationToken cancellationToken = default);

    Task ReleaseReservationAsync(string paymentReference, CancellationToken cancellationToken = default);
}

public sealed record FraudCheckResult(bool IsApproved, string? Reason = null);

public interface IPaymentFeeCalculator
{
    Task<FeeCalculationResult> CalculateAsync(
        string billerCode,
        decimal amount,
        IReadOnlyDictionary<string, string> parameters,
        CancellationToken cancellationToken = default);
}

public sealed record FeeCalculationResult(decimal FeeAmount, decimal TotalAmount);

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
        decimal feeAmount,
        CancellationToken cancellationToken = default);
}

public sealed record WalletOperationResult(bool Succeeded, string? ErrorCode = null, string? ErrorMessage = null);

// Stable Part-A port; the implementation routes through Part-C's adapter factory.
public interface IBillerGateway
{
    Task ValidateAsync(string billerCode, IReadOnlyDictionary<string, string> parameters, CancellationToken cancellationToken = default);
    Task<BillerPaymentResult> PayAsync(BillerPaymentRequest request, CancellationToken cancellationToken = default);
    Task<BillerPaymentResult> CheckStatusAsync(string billerCode, string paymentReference, CancellationToken cancellationToken = default);
}

public sealed record BillerPaymentRequest(
    Guid PaymentId,
    string BillerCode,
    decimal Amount,
    string Currency,
    IReadOnlyDictionary<string, string> Parameters);

public enum BillerPaymentStatus { Completed, Refused, Pending, Timeout }

public sealed record BillerPaymentResult(
    BillerPaymentStatus Status,
    string? BillerReference = null,
    string? RefusalReason = null);
