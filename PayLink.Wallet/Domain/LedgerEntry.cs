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
    DateTime CreatedAtUtc);