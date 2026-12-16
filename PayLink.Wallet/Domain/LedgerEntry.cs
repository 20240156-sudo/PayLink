namespace PayLink.Wallet.Domain;

public enum BalanceBucket { Available, Held }
public enum EntryDirection { Credit, Debit }
public enum LedgerEntryType
{
    TopUp, Hold, HoldRelease, FinalCharge, FeeIncome,
    AgentCommission, Refund, CommissionReversal, Compensating
}

public record LedgerEntry(
    LedgerEntryType EntryType,
    BalanceBucket Bucket,
    EntryDirection Direction,
    decimal Amount,
    string OperationId,
    DateTime CreatedAtUtc)
{
    public Guid Id { get; init; } = Guid.NewGuid();   // the row's key
    public Guid WalletId { get; init; }               // which wallet this line belongs to
    public string? PaymentReference { get; init; }    // links the line to A's payment (no foreign key)
}