namespace PayLink.Wallet.Contracts;

public record FraudCheckRequest(string PaymentReference, Guid CustomerId, Guid? AgentId, Guid ServiceId, decimal BillAmount);
public record FraudResult(bool Allowed, string? ReasonCode); // ACCOUNT_BLOCKED, DAILY_LIMIT_EXCEEDED, VELOCITY_BLOCKED

public record FeeRequest(Guid BillerId, Guid ServiceId, decimal BillAmount, DateTime AtTimeUtc);
public record FeeResult(decimal Fee, string RuleApplied);

public interface IPaymentFraudChecker
{
    Task<FraudResult> EvaluateAsync(FraudCheckRequest request);
    Task ReleaseReservationAsync(string paymentReference);
}

public interface IPaymentFeeCalculator
{
    Task<FeeResult> CalculateAsync(FeeRequest request);
}