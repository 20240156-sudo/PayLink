using Microsoft.EntityFrameworkCore;
using PayLink.Wallet.Contracts;
using PayLink.Wallet.Domain;

namespace PayLink.Wallet.Infrastructure;

public class WalletOptions
{
    public decimal CommissionRate { get; set; } = 0.40m;   // agent gets 40% of the fee
}

public class EfWalletGateway : IWalletPaymentGateway
{
    private readonly WalletDbContext _db;
    private readonly WalletOptions _options;

    public EfWalletGateway(WalletDbContext db, WalletOptions options)
    {
        _db = db;
        _options = options;
    }

    public async Task<Guid?> GetWalletIdAsync(Guid customerId)
        => await _db.Wallets
            .Where(w => w.CustomerId == customerId)
            .Select(w => (Guid?)w.Id)
            .FirstOrDefaultAsync();

    public async Task<HoldResult> HoldFundsAsync(HoldRequest request)
    {
        await using var tx = await _db.Database.BeginTransactionAsync();

        var wallet = await LoadLockedAsync(request.WalletId)
            ?? throw new InvalidOperationException($"Wallet {request.WalletId} not found.");

        if (wallet.Entries.Any(e => e.EntryType == LedgerEntryType.Hold && e.OperationId == request.OperationId))
            return new HoldResult(HoldStatus.AlreadyHeld);

        try
        {
            wallet.Hold(request.TotalAmount, request.OperationId, request.PaymentReference);
        }
        catch (InsufficientFundsException)
        {
            return new HoldResult(HoldStatus.InsufficientFunds);
        }

        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        return new HoldResult(HoldStatus.Held);
    }

    public async Task<ReleaseResult> ReleaseHoldAsync(ReleaseRequest request)
    {
        await using var tx = await _db.Database.BeginTransactionAsync();

        var wallet = await LoadByHoldAsync(request.OperationId);
        if (wallet is null)
            return new ReleaseResult(ReleaseStatus.NothingHeld, false);

        if (wallet.Release(request.OperationId, request.PaymentReference))
        {
            await _db.SaveChangesAsync();
            await tx.CommitAsync();
            return new ReleaseResult(ReleaseStatus.Released, true);
        }

        var alreadyReleased = wallet.Entries.Any(e =>
            e.EntryType == LedgerEntryType.HoldRelease && e.OperationId == request.OperationId);

        return new ReleaseResult(alreadyReleased ? ReleaseStatus.AlreadyReleased : ReleaseStatus.NothingHeld, false);
    }

    // Note: request.FeeAmount is not used yet. Recording the fee as platform income comes in a later step.
    public async Task<SettleResult> SettleHoldAsync(SettleRequest request)
    {
        await using var tx = await _db.Database.BeginTransactionAsync();

        var wallet = await LoadByHoldAsync(request.OperationId);
        if (wallet is null)
            return new SettleResult(SettleStatus.NothingHeld);

        if (wallet.Settle(request.OperationId, request.PaymentReference))
        {
            await _db.SaveChangesAsync();
            await tx.CommitAsync();
            return new SettleResult(SettleStatus.Settled);
        }

        var alreadySettled = wallet.Entries.Any(e =>
            e.EntryType == LedgerEntryType.FinalCharge && e.OperationId == request.OperationId);

        return new SettleResult(alreadySettled ? SettleStatus.AlreadySettled : SettleStatus.NothingHeld);
    }

    public async Task<CommissionResult> CreditCommissionAsync(CommissionRequest request)
    {
        var agentWalletId = await _db.Wallets
            .Where(w => w.AgentId == request.AgentId)
            .Select(w => (Guid?)w.Id)
            .FirstOrDefaultAsync();

        if (agentWalletId is null)
            return new CommissionResult(CommissionStatus.NoCommission, 0m);

        await using var tx = await _db.Database.BeginTransactionAsync();

        var wallet = await LoadLockedAsync(agentWalletId.Value);
        if (wallet is null)
            return new CommissionResult(CommissionStatus.NoCommission, 0m);

        var existing = wallet.Entries.FirstOrDefault(e =>
            e.EntryType == LedgerEntryType.AgentCommission && e.OperationId == request.OperationId);
        if (existing is not null)
            return new CommissionResult(CommissionStatus.AlreadyCredited, existing.Amount);

        var amount = wallet.CreditCommission(request.FeeAmount, _options.CommissionRate,
            request.OperationId, request.PaymentReference);
        if (amount == 0m)
            return new CommissionResult(CommissionStatus.NoCommission, 0m);

        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        return new CommissionResult(CommissionStatus.Credited, amount);
    }

    // finds the wallet that holds this payment's money (via the Hold ledger line), then locks and loads it
    private async Task<WalletAccount?> LoadByHoldAsync(string holdOperationId)
    {
        var walletId = await _db.LedgerEntries
            .Where(e => e.OperationId == holdOperationId && e.EntryType == LedgerEntryType.Hold)
            .Select(e => (Guid?)e.WalletId)
            .FirstOrDefaultAsync();

        return walletId is null ? null : await LoadLockedAsync(walletId.Value);
    }

    // takes a per-wallet lock that lasts until the transaction ends, THEN loads the wallet with its entries
    private async Task<WalletAccount?> LoadLockedAsync(Guid walletId)
    {
        var lockKey = walletId.ToString();
        await _db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtext({lockKey}))");

        return await _db.Wallets
            .Include(w => w.Entries)
            .SingleOrDefaultAsync(w => w.Id == walletId);
    }
}