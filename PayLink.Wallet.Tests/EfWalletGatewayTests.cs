using Microsoft.EntityFrameworkCore;
using PayLink.Wallet.Contracts;
using PayLink.Wallet.Domain;
using PayLink.Wallet.Infrastructure;

namespace PayLink.Wallet.Tests;

public static class TestDb
{
    private static readonly object MigrationLock = new();
    private static bool _migrated;

    public static string? ConnectionString => Environment.GetEnvironmentVariable("ConnectionStrings__Default");

    public static WalletDbContext NewContext()
    {
        var options = new DbContextOptionsBuilder<WalletDbContext>()
            .UseNpgsql(ConnectionString, b => b.MigrationsHistoryTable("__ef_migrations_wallet"))
            .Options;
        var db = new WalletDbContext(options);
        lock (MigrationLock)
        {
            if (!_migrated)
            {
                db.Database.Migrate();
                _migrated = true;
            }
        }
        return db;
    }
}

// like [Fact], but skipped when there is no database connection string
public class RequiresDatabaseFactAttribute : FactAttribute
{
    public RequiresDatabaseFactAttribute()
    {
        if (string.IsNullOrEmpty(TestDb.ConnectionString))
            Skip = "Set ConnectionStrings__Default to run the database tests.";
    }
}

public class EfWalletGatewayTests
{
    private static async Task<Guid> SeedWalletAsync(decimal balance)
    {
        await using var db = TestDb.NewContext();
        var wallet = new WalletAccount { OwnerType = WalletOwnerType.Platform };
        wallet.TopUp(balance, $"seed-{wallet.Id}");
        db.Wallets.Add(wallet);
        await db.SaveChangesAsync();
        return wallet.Id;
    }

    private static async Task<WalletAccount> ReloadAsync(Guid walletId)
    {
        await using var db = TestDb.NewContext();
        return await db.Wallets.Include(w => w.Entries).SingleAsync(w => w.Id == walletId);
    }

    // each call gets its own fresh DbContext, like separate web requests
    private static async Task<T> Call<T>(Func<EfWalletGateway, Task<T>> action)
    {
        await using var db = TestDb.NewContext();
        return await action(new EfWalletGateway(db, new WalletOptions()));
    }

    private static string NewId() => Guid.NewGuid().ToString();

    [RequiresDatabaseFact]
    public async Task Hold_IsSavedInTheDatabase()
    {
        var walletId = await SeedWalletAsync(500m);

        var result = await Call(g => g.HoldFundsAsync(new HoldRequest(NewId(), "pay-1", walletId, 100m)));

        Assert.Equal(HoldStatus.Held, result.Status);
        var wallet = await ReloadAsync(walletId);
        Assert.Equal(400m, wallet.Available);
        Assert.Equal(100m, wallet.Held);
        Assert.All(wallet.Entries.Where(e => e.EntryType == LedgerEntryType.Hold),
            e => Assert.Equal("pay-1", e.PaymentReference));
    }

    [RequiresDatabaseFact]
    public async Task Hold_SameOperationTwice_HoldsOnlyOnce()
    {
        var walletId = await SeedWalletAsync(500m);
        var op = NewId();

        var first = await Call(g => g.HoldFundsAsync(new HoldRequest(op, "pay-1", walletId, 100m)));
        var second = await Call(g => g.HoldFundsAsync(new HoldRequest(op, "pay-1", walletId, 100m)));

        Assert.Equal(HoldStatus.Held, first.Status);
        Assert.Equal(HoldStatus.AlreadyHeld, second.Status);
        Assert.Equal(100m, (await ReloadAsync(walletId)).Held);
    }

    [RequiresDatabaseFact]
    public async Task Hold_InsufficientFunds_ChangesNothing()
    {
        var walletId = await SeedWalletAsync(50m);

        var result = await Call(g => g.HoldFundsAsync(new HoldRequest(NewId(), "pay-1", walletId, 100m)));

        Assert.Equal(HoldStatus.InsufficientFunds, result.Status);
        var wallet = await ReloadAsync(walletId);
        Assert.Equal(50m, wallet.Available);
        Assert.Equal(0m, wallet.Held);
    }

    [RequiresDatabaseFact]
    public async Task Release_ReturnsTheMoney_AndASecondReleaseIsHarmless()
    {
        var walletId = await SeedWalletAsync(500m);
        var op = NewId();
        await Call(g => g.HoldFundsAsync(new HoldRequest(op, "pay-1", walletId, 100m)));

        var first = await Call(g => g.ReleaseHoldAsync(new ReleaseRequest(op, "pay-1", "biller failed")));
        var second = await Call(g => g.ReleaseHoldAsync(new ReleaseRequest(op, "pay-1", "biller failed")));

        Assert.Equal(ReleaseStatus.Released, first.Status);
        Assert.True(first.MoneyReleased);
        Assert.Equal(ReleaseStatus.AlreadyReleased, second.Status);
        Assert.False(second.MoneyReleased);
        var wallet = await ReloadAsync(walletId);
        Assert.Equal(500m, wallet.Available);
        Assert.Equal(0m, wallet.Held);
    }

    [RequiresDatabaseFact]
    public async Task Settle_ChargesOnce_AndALaterReleaseDoesNothing()
    {
        var walletId = await SeedWalletAsync(500m);
        var op = NewId();
        await Call(g => g.HoldFundsAsync(new HoldRequest(op, "pay-1", walletId, 100m)));

        var first = await Call(g => g.SettleHoldAsync(new SettleRequest(op, "pay-1", 2.50m)));
        var second = await Call(g => g.SettleHoldAsync(new SettleRequest(op, "pay-1", 2.50m)));
        var release = await Call(g => g.ReleaseHoldAsync(new ReleaseRequest(op, "pay-1", "too late")));

        Assert.Equal(SettleStatus.Settled, first.Status);
        Assert.Equal(SettleStatus.AlreadySettled, second.Status);
        Assert.Equal(ReleaseStatus.NothingHeld, release.Status);
        var wallet = await ReloadAsync(walletId);
        Assert.Equal(400m, wallet.Available);
        Assert.Equal(0m, wallet.Held);
    }

    [RequiresDatabaseFact]
    public async Task Release_UnknownOperation_NothingHeld()
    {
        var result = await Call(g => g.ReleaseHoldAsync(new ReleaseRequest(NewId(), "pay-x", "unknown")));

        Assert.Equal(ReleaseStatus.NothingHeld, result.Status);
        Assert.False(result.MoneyReleased);
    }

    [RequiresDatabaseFact]
    public async Task ConcurrentHolds_NeverSpendMoreThanTheBalance()
    {
        var walletId = await SeedWalletAsync(500m);

        // ten payments of 100 race for a wallet that only has 500
        var tasks = Enumerable.Range(0, 10).Select(i =>
            Call(g => g.HoldFundsAsync(new HoldRequest(NewId(), $"pay-{i}", walletId, 100m))));
        var results = await Task.WhenAll(tasks);

        Assert.Equal(5, results.Count(r => r.Status == HoldStatus.Held));
        Assert.Equal(5, results.Count(r => r.Status == HoldStatus.InsufficientFunds));
        var wallet = await ReloadAsync(walletId);
        Assert.Equal(0m, wallet.Available);
        Assert.Equal(500m, wallet.Held);
    }
}