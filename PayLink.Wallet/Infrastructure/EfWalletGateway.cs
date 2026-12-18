using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PayLink.Wallet.Contracts;
using PayLink.Wallet.Domain;

namespace PayLink.Wallet.Infrastructure;

public class WalletOptions
{
    public decimal CommissionRate { get; set; } = 0.40m;   // fallback when system_config has no valid rate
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

    // The held money goes back to the available balance, and one refund row records it (same transaction).
    public async Task<ReleaseResult> ReleaseHoldAsync(ReleaseRequest request)
    {
        await using var tx = await _db.Database.BeginTransactionAsync();

        var wallet = await LoadByHoldAsync(request.OperationId);
        if (wallet is null)
            return new ReleaseResult(ReleaseStatus.NothingHeld, false);

        if (wallet.Release(request.OperationId, request.PaymentReference))
        {
            var amount = wallet.Entries
                .Where(e => e.EntryType == LedgerEntryType.HoldRelease && e.OperationId == request.OperationId)
                .Select(e => e.Amount)
                .DefaultIfEmpty(0m)
                .Max();

            _db.Refunds.Add(new RefundRecord
            {
                Id = Guid.NewGuid(),
                WalletId = wallet.Id,
                PaymentReference = request.PaymentReference,
                OperationId = request.OperationId,
                Amount = amount,
                Reason = Truncate(request.Reason, 200),
                CreatedAtUtc = DateTime.UtcNow
            });

            await _db.SaveChangesAsync();
            await tx.CommitAsync();
            return new ReleaseResult(ReleaseStatus.Released, true);
        }

        var alreadyReleased = wallet.Entries.Any(e =>
            e.EntryType == LedgerEntryType.HoldRelease && e.OperationId == request.OperationId);

        return new ReleaseResult(alreadyReleased ? ReleaseStatus.AlreadyReleased : ReleaseStatus.NothingHeld, false);
    }

    // The customer's held money leaves the wallet; the fee part of it becomes platform income (same transaction).
    public async Task<SettleResult> SettleHoldAsync(SettleRequest request)
    {
        if (request.FeeAmount < 0m)
            throw new ArgumentOutOfRangeException(nameof(request), "FeeAmount cannot be negative.");

        await using var tx = await _db.Database.BeginTransactionAsync();

        var wallet = await LoadByHoldAsync(request.OperationId);
        if (wallet is null)
            return new SettleResult(SettleStatus.NothingHeld);

        if (wallet.Settle(request.OperationId, request.PaymentReference))
        {
            // lock order is always: owner wallet first, platform wallet last (so two payments can never deadlock)
            var platform = await LoadPlatformWalletAsync();
            platform.RecordFeeIncome(request.FeeAmount, request.OperationId, request.PaymentReference);

            await _db.SaveChangesAsync();
            await tx.CommitAsync();
            return new SettleResult(SettleStatus.Settled);
        }

        var alreadySettled = wallet.Entries.Any(e =>
            e.EntryType == LedgerEntryType.FinalCharge && e.OperationId == request.OperationId);

        return new SettleResult(alreadySettled ? SettleStatus.AlreadySettled : SettleStatus.NothingHeld);
    }

    // The agent receives the commission; the platform pays it out of its fee income (same transaction).
    // The rate comes from system_config (editable without redeploying), with the options value as fallback.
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

        var rate = await GetCommissionRateAsync();

        var amount = wallet.CreditCommission(request.FeeAmount, rate,
            request.OperationId, request.PaymentReference);
        if (amount == 0m)
            return new CommissionResult(CommissionStatus.NoCommission, 0m);

        var platform = await LoadPlatformWalletAsync();
        platform.PayOutCommission(amount, request.OperationId, request.PaymentReference);

        _db.CommissionAdjustments.Add(new CommissionAdjustment
        {
            Id = Guid.NewGuid(),
            AgentId = request.AgentId,
            PaymentReference = request.PaymentReference,
            OperationId = request.OperationId,
            Type = CommissionAdjustmentType.Credit,
            Amount = amount,
            Rate = rate,
            CreatedAtUtc = DateTime.UtcNow
        });

        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        return new CommissionResult(CommissionStatus.Credited, amount);
    }

    private async Task<decimal> GetCommissionRateAsync()
    {
        var value = await _db.SystemConfig
            .Where(c => c.Key == ConfigKeys.CommissionRate)
            .Select(c => c.Value)
            .FirstOrDefaultAsync();

        return decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var rate)
               && rate >= 0m && rate <= 1m
            ? rate
            : _options.CommissionRate;
    }

    private static string Truncate(string? value, int maxLength)
        => string.IsNullOrEmpty(value) ? "" : value.Length <= maxLength ? value : value[..maxLength];

    private async Task<WalletAccount> LoadPlatformWalletAsync()
        => await LoadLockedAsync(PlatformWallet.Id)
            ?? throw new InvalidOperationException("The platform wallet is missing. Apply the database migrations.");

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