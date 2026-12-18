namespace PayLink.Wallet.Infrastructure;

// One row per released hold: the money that went back to the customer's wallet after a failed payment.
public class RefundRecord
{
    public Guid Id { get; set; }
    public Guid WalletId { get; set; }
    public string PaymentReference { get; set; } = "";
    public string OperationId { get; set; } = "";
    public decimal Amount { get; set; }
    public string Reason { get; set; } = "";
    public DateTime CreatedAtUtc { get; set; }
}

public enum CommissionAdjustmentType { Credit, Reversal }

// One row per commission paid to an agent (or reversed later), with the rate that was used.
public class CommissionAdjustment
{
    public Guid Id { get; set; }
    public Guid AgentId { get; set; }
    public string PaymentReference { get; set; } = "";
    public string OperationId { get; set; } = "";
    public CommissionAdjustmentType Type { get; set; }
    public decimal Amount { get; set; }
    public decimal Rate { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

// Editable settings (for example the commission rate) so values change without redeploying.
public class SystemConfigEntry
{
    public string Key { get; set; } = "";
    public string Value { get; set; } = "";
    public DateTime UpdatedAtUtc { get; set; }
}

public static class ConfigKeys
{
    public const string CommissionRate = "commission.rate";
}