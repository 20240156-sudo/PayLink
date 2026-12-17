using Microsoft.EntityFrameworkCore;
using PayLink.Wallet.Contracts;
using PayLink.Wallet.Domain;
using PayLink.Wallet.Infrastructure;

namespace PayLink.Wallet.Tests;

public class PlatformFeeIncomeTests
{
    private static WalletAccount NewPlatformWallet() => new() { OwnerType = WalletOwnerType.Platform };

    // ---------- domain tests (no database) ----------

    [Fact]
    public void RecordFeeIncome_CreditsThePlatformWallet()
    {
        var platform = NewPlatformWallet();

        var recorded = platform.RecordFeeIncome(2.50m, "pay-1", "pay-1");

        Assert.True(recorded);
        Assert.Equal(2.50m, platform.Available);
    }

    [Fact]
    public void RecordFeeIncome_SameOperationTwice_CountsOnce()
    {
        var platform = NewPlatformWallet();

        platform.RecordFeeIncome(2.50m, "pay-1", "pay-1");
        var second = platform.RecordFeeIncome(2.50m, "pay-1", "pay-1");

        Assert.False(second);
        Assert.Equal(2.50m, platform.Available);
    }

    [Fact]
    public void RecordFeeIncome_ZeroFee_RecordsNothing()
    {
        var platform = NewPlatformWallet();

        Assert.False(platform.RecordFeeIncome(0m, "pay-1", "pay-1"));
        Assert.Empty(platform.Entries);
    }

    [Fact]
    public void PayOutCommission_IsTakenFromTheFeeIncome()
    {
        var platform = NewPlatformWallet();
        platform.RecordFeeIncome(2.50m, "pay-1", "pay-1");

        var paid = platform.PayOutCommission(1.00m, "pay-1", "pay-1");
        var paidAgain = platform.PayOutCommission(1.00m, "pay-1", "pay-1");

        Assert.True(paid);
        Assert.False(paidAgain);
        Assert.Equal(1.50m, platform.Available);
    }

    [Fact]
    public void CustomerWallet_CannotRecordFeeIncome()
    {
        var customerWallet = new WalletAccount { OwnerType = WalletOwnerType.Customer, CustomerId = Guid.NewGuid() };

        Assert.Throws<InvalidOperationException>(() => customerWallet.RecordFeeIncome(2.50m, "pay-1", "pay-1"));
    }

    // ---------- database tests (real PostgreSQL) ----------

    private static WalletDbContext NewDb()
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Default")!;
        var options = new DbContextOptionsBuilder<WalletDbContext>().UseNpgsql(connectionString).Options;
        return new WalletDbContext(options);
    }

    private static EfWalletGateway NewGateway(WalletDbContext db) => new(db, new WalletOptions());

    private static async Task<Guid> CreateFundedWalletAsync(decimal balance)
    {
        var customer = new Customer
        {
            Name = "Fee Test",
            PhoneNumber = "010" + Random.Shared.Next(10_000_000, 99_999_999),
            PasswordHash = "hash-value"
        };
        var wallet = new WalletAccount { OwnerType = WalletOwnerType.Customer, CustomerId = customer.Id };
        wallet.TopUp(balance, "seed-" + Guid.NewGuid());

        using var db = NewDb();
        db.Customers.Add(customer);
        db.Wallets.Add(wallet);
        await db.SaveChangesAsync();
        return wallet.Id;
    }

    private static async Task<List<LedgerEntry>> PlatformEntriesAsync(string operationId)
    {
        using var db = NewDb();
        return await db.LedgerEntries
            .Where(e => e.WalletId == PlatformWallet.Id && e.OperationId == operationId)
            .ToListAsync();
    }

    [RequiresDatabaseFact]
    public async Task Settle_RecordsTheFeeAsPlatformIncome_AndAReplayDoesNotRecordItAgain()
    {
        var walletId = await CreateFundedWalletAsync(500m);
        var op = "pay-" + Guid.NewGuid();

        using (var db = NewDb())
        {
            var gateway = NewGateway(db);
            await gateway.HoldFundsAsync(new HoldRequest(op, op, walletId, 102.50m));
            var settled = await gateway.SettleHoldAsync(new SettleRequest(op, op, 2.50m));
            Assert.Equal(SettleStatus.Settled, settled.Status);
        }

        using (var db = NewDb())
        {
            var replay = await NewGateway(db).SettleHoldAsync(new SettleRequest(op, op, 2.50m));
            Assert.Equal(SettleStatus.AlreadySettled, replay.Status);
        }

        var entries = await PlatformEntriesAsync(op);
        var income = Assert.Single(entries);
        Assert.Equal(LedgerEntryType.FeeIncome, income.EntryType);
        Assert.Equal(EntryDirection.Credit, income.Direction);
        Assert.Equal(2.50m, income.Amount);
    }

    [RequiresDatabaseFact]
    public async Task ReleasedPayment_RecordsNoFeeIncome()
    {
        var walletId = await CreateFundedWalletAsync(500m);
        var op = "pay-" + Guid.NewGuid();

        using (var db = NewDb())
        {
            var gateway = NewGateway(db);
            await gateway.HoldFundsAsync(new HoldRequest(op, op, walletId, 102.50m));
            var released = await gateway.ReleaseHoldAsync(new ReleaseRequest(op, op, "BILLER_FAILED"));
            Assert.True(released.MoneyReleased);
        }

        Assert.Empty(await PlatformEntriesAsync(op));
    }

    [RequiresDatabaseFact]
    public async Task Commission_IsPaidOutOfThePlatformFeeIncome()
    {
        var walletId = await CreateFundedWalletAsync(500m);
        var op = "pay-" + Guid.NewGuid();

        var agent = new Agent
        {
            Name = "Agent Test",
            TerminalCode = "T" + Guid.NewGuid().ToString("N")[..12],
            PhoneNumber = "011" + Random.Shared.Next(10_000_000, 99_999_999),
            PasswordHash = "hash-value"
        };
        var agentWallet = new WalletAccount { OwnerType = WalletOwnerType.Agent, AgentId = agent.Id };
        using (var db = NewDb())
        {
            db.Agents.Add(agent);
            db.Wallets.Add(agentWallet);
            await db.SaveChangesAsync();
        }

        using (var db = NewDb())
        {
            var gateway = NewGateway(db);
            await gateway.HoldFundsAsync(new HoldRequest(op, op, walletId, 102.50m));
            await gateway.SettleHoldAsync(new SettleRequest(op, op, 2.50m));
        }

        using (var db = NewDb())
        {
            var commission = await NewGateway(db).CreditCommissionAsync(new CommissionRequest(op, op, agent.Id, 2.50m));
            Assert.Equal(CommissionStatus.Credited, commission.Status);
            Assert.Equal(1.00m, commission.Amount);
        }

        using (var db = NewDb())
        {
            var replay = await NewGateway(db).CreditCommissionAsync(new CommissionRequest(op, op, agent.Id, 2.50m));
            Assert.Equal(CommissionStatus.AlreadyCredited, replay.Status);
        }

        // platform keeps fee (2.50) minus commission (1.00) = 1.50
        var entries = await PlatformEntriesAsync(op);
        Assert.Equal(2, entries.Count);
        var net = entries.Sum(e => e.Direction == EntryDirection.Credit ? e.Amount : -e.Amount);
        Assert.Equal(1.50m, net);
    }
}