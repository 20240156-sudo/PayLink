namespace PayLink.Wallet.Domain;

public enum WalletOwnerType { Customer, Agent, Platform }
public class WalletAccount
{

    public Guid Id { get; init; } = Guid.NewGuid();
    public WalletOwnerType OwnerType { get; init; } = WalletOwnerType.Customer;
    public Guid? CustomerId { get; init; }
    public Guid? AgentId { get; init; }
    public string Currency { get; init; } = "EGP";

    private readonly List<LedgerEntry> _entries = new();

    public IReadOnlyList<LedgerEntry> Entries => _entries;
    public decimal Available => Balance(BalanceBucket.Available);
    public decimal Held => Balance(BalanceBucket.Held);

public void TopUp(decimal amount, string operationId)
{
    // same operationId + type already recorded → do nothing
    if (HasEntry(LedgerEntryType.TopUp, operationId)) return;

    Add(LedgerEntryType.TopUp, BalanceBucket.Available, EntryDirection.Credit, amount, operationId);
}

    public void Hold(decimal amount, string operationId)
    {
        if (_entries.Any(e => e.EntryType == LedgerEntryType.Hold && e.OperationId == operationId))
            return; // already processed: same operationId, no second hold

        if (amount > Available)
            throw new InsufficientFundsException();

        Add(LedgerEntryType.Hold, BalanceBucket.Available, EntryDirection.Debit, amount, operationId);
        Add(LedgerEntryType.Hold, BalanceBucket.Held, EntryDirection.Credit, amount, operationId);
    }

    private void Add(LedgerEntryType type, BalanceBucket bucket, EntryDirection direction, decimal amount, string operationId)
    {
        _entries.Add(new LedgerEntry(type, bucket, direction, amount, operationId, DateTime.UtcNow) { WalletId = Id} );
    }

    private decimal Balance(BalanceBucket bucket) =>
        _entries.Where(e => e.Bucket == bucket)
                .Sum(e => e.Direction == EntryDirection.Credit ? e.Amount : -e.Amount);

    public bool Release(string holdOperationId)
    {
        if (IsHoldClosed(holdOperationId))
            return false;

        var heldAmount = HeldAmount(holdOperationId);
        if (heldAmount == 0m)
            return false;

        Add(LedgerEntryType.HoldRelease, BalanceBucket.Held, EntryDirection.Debit, heldAmount, holdOperationId);
        Add(LedgerEntryType.HoldRelease, BalanceBucket.Available, EntryDirection.Credit, heldAmount, holdOperationId);
        return true;
    }


    public bool Settle(string holdOperationId)
    {
        if (IsHoldClosed(holdOperationId))
            return false;

        var heldAmount = HeldAmount(holdOperationId);
        if (heldAmount == 0m)
            return false;

        Add(LedgerEntryType.FinalCharge, BalanceBucket.Held, EntryDirection.Debit, heldAmount, holdOperationId);
        return true;
    }


    private bool IsHoldClosed(string holdOperationId) =>
        _entries.Any(e => e.OperationId == holdOperationId
            && (e.EntryType == LedgerEntryType.HoldRelease || e.EntryType == LedgerEntryType.FinalCharge));

    private decimal HeldAmount(string holdOperationId) =>
        _entries.Where(e => e.EntryType == LedgerEntryType.Hold
                            && e.Bucket == BalanceBucket.Held
                            && e.OperationId == holdOperationId)
                .Sum(e => e.Amount);


    public decimal CreditCommission(decimal feeAmount, decimal rate, string operationId)
    {
        var alreadyCredited = _entries.Any(e =>
            e.EntryType == LedgerEntryType.AgentCommission && e.OperationId == operationId);
        if (alreadyCredited)
            return 0m;

        var commission = Math.Round(feeAmount * rate, 2, MidpointRounding.AwayFromZero);
        if (commission == 0m)
            return 0m;

        Add(LedgerEntryType.AgentCommission, BalanceBucket.Available, EntryDirection.Credit, commission, operationId);
        return commission;
    }
    
    private bool HasEntry(LedgerEntryType type, string operationId) =>
       _entries.Any(e => e.EntryType == type && e.OperationId == operationId);

                
}             