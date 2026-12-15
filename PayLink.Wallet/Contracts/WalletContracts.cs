namespace PayLink.Wallet.Contracts;

public record HoldRequest(string OperationId, string PaymentReference, Guid WalletId, decimal TotalAmount);
public record ReleaseRequest(string OperationId, string PaymentReference, string Reason);
public record SettleRequest(string OperationId, string PaymentReference, decimal FeeAmount);
public record CommissionRequest(string OperationId, string PaymentReference, Guid AgentId, decimal FeeAmount);

public enum HoldStatus { Held, AlreadyHeld, InsufficientFunds }
public enum ReleaseStatus { Released, AlreadyReleased, NothingHeld }
public enum SettleStatus { Settled, AlreadySettled, NothingHeld }
public enum CommissionStatus { Credited, AlreadyCredited, NoCommission }

public record HoldResult(HoldStatus Status);
public record ReleaseResult(ReleaseStatus Status, bool MoneyReleased);
public record SettleResult(SettleStatus Status);
public record CommissionResult(CommissionStatus Status, decimal Amount);

public interface IWalletPaymentGateway
{
    Task<HoldResult> HoldFundsAsync(HoldRequest request);
    Task<ReleaseResult> ReleaseHoldAsync(ReleaseRequest request);
    Task<SettleResult> SettleHoldAsync(SettleRequest request);
    Task<CommissionResult> CreditCommissionAsync(CommissionRequest request);
    Task<Guid?> GetWalletIdAsync(Guid customerId);
}