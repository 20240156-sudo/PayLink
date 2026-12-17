using PayLink.Wallet.Application.Fraud;
using PayLink.Wallet.Contracts;
using PayLink.Wallet.Domain;

namespace PayLink.Wallet.Tests;

public class FixedClock : IClock
{
    public DateTime UtcNow { get; set; }
}

public class FakeFraudAccountStore : IFraudAccountStore
{
    private readonly Dictionary<Guid, FraudAccount> _accounts = new();

    public void Add(FraudAccount account) => _accounts[account.Id] = account;

    public FraudAccount? Find(Guid customerId)
        => _accounts.TryGetValue(customerId, out var a) ? a : null;

    public void BlockTemporarily(Guid customerId, DateTime untilUtc)
    {
        var a = _accounts[customerId];
        _accounts[customerId] = a with { Status = AccountStatus.TemporarilyBlocked, BlockedUntil = untilUtc };
    }
}

public class FraudTestCatalog : IBillerCatalog
{
    private readonly Dictionary<Guid, BillerServiceInfo> _services = new();

    public void AddService(Guid serviceId, decimal min, decimal max)
        => _services[serviceId] = new BillerServiceInfo(serviceId, Guid.NewGuid(), "svc", "Electricity",
            true, true, min, max, new List<string>());

    public Task<BillerInfo?> GetBillerAsync(Guid billerId) => Task.FromResult<BillerInfo?>(null);

    public Task<BillerServiceInfo?> GetServiceAsync(Guid serviceId)
        => Task.FromResult(_services.TryGetValue(serviceId, out var s) ? s : null);

    public Task<IReadOnlyList<BillerServiceInfo>> GetServicesForBillerAsync(Guid billerId)
        => Task.FromResult<IReadOnlyList<BillerServiceInfo>>(new List<BillerServiceInfo>());
}

public class FraudTests
{
    private static readonly DateTime T0 = new(2026, 12, 16, 10, 0, 0, DateTimeKind.Utc);

    private readonly FixedClock _clock = new() { UtcNow = T0 };
    private readonly FakeFraudAccountStore _accounts = new();
    private readonly FraudTestCatalog _catalog = new();
    private readonly Guid _customer = Guid.NewGuid();
    private readonly Guid _serviceId = Guid.NewGuid();
    private readonly FraudService _fraud;
    private int _counter;

    public FraudTests()
    {
        _catalog.AddService(_serviceId, 1m, 100_000m);   // wide service range: the global range decides
        GivenAccount();                                  // default: active, Verified
        _fraud = new FraudService(_catalog, _accounts, new InMemoryVelocityTracker(),
            new InMemoryDailyLimitStore(), _clock, new FraudOptions());
    }

    private void GivenAccount(VerificationLevel level = VerificationLevel.Verified,
        AccountStatus status = AccountStatus.Active, DateTime? blockedUntil = null)
        => _accounts.Add(new FraudAccount(_customer, level, status, blockedUntil));

    private Task<FraudResult> Evaluate(decimal amount, string? reference = null, Guid? serviceId = null)
        => _fraud.EvaluateAsync(new FraudCheckRequest(reference ?? $"pay-{++_counter}", _customer, null,
            serviceId ?? _serviceId, amount));

    // ---------- FR-18: amount range ----------
    [Fact]
    public async Task Range_BelowMinimum_IsRejected()
    {
        var result = await Evaluate(4.99m);

        Assert.False(result.Allowed);
        Assert.Equal("AMOUNT_BELOW_MIN", result.ReasonCode);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(10000)]
    public async Task Range_ExactBoundaries_AreAllowed(decimal amount)
    {
        var result = await Evaluate(amount);

        Assert.True(result.Allowed);
    }

    [Fact]
    public async Task Range_AboveMaximum_IsRejected()
    {
        var result = await Evaluate(10000.01m);

        Assert.False(result.Allowed);
        Assert.Equal("AMOUNT_ABOVE_MAX", result.ReasonCode);
    }

    [Fact]
    public async Task Range_ServiceMinimumIsHigher_ServiceMinimumWins()
    {
        var service = Guid.NewGuid();
        _catalog.AddService(service, 50m, 500m);

        var result = await Evaluate(20m, serviceId: service);

        Assert.Equal("AMOUNT_BELOW_MIN", result.ReasonCode);
    }

    [Fact]
    public async Task Range_ServiceMaximumIsLower_ServiceMaximumWins()
    {
        var service = Guid.NewGuid();
        _catalog.AddService(service, 50m, 500m);

        var result = await Evaluate(600m, serviceId: service);

        Assert.Equal("AMOUNT_ABOVE_MAX", result.ReasonCode);
    }

    [Fact]
    public async Task Range_UnknownService_UsesOnlyTheGlobalRange()
    {
        var result = await Evaluate(100m, serviceId: Guid.NewGuid());

        Assert.True(result.Allowed);
    }

    // ---------- FR-29: blocked accounts ----------
    [Fact]
    public async Task Blocked_Account_IsRejected()
    {
        GivenAccount(status: AccountStatus.Blocked);

        var result = await Evaluate(100m);

        Assert.Equal("ACCOUNT_BLOCKED", result.ReasonCode);
    }

    [Fact]
    public async Task TemporaryBlock_StillActive_IsRejected()
    {
        GivenAccount(status: AccountStatus.TemporarilyBlocked, blockedUntil: T0.AddMinutes(10));

        var result = await Evaluate(100m);

        Assert.Equal("ACCOUNT_BLOCKED", result.ReasonCode);
    }

    [Fact]
    public async Task TemporaryBlock_Expired_IsAllowed()
    {
        GivenAccount(status: AccountStatus.TemporarilyBlocked, blockedUntil: T0.AddMinutes(-1));

        var result = await Evaluate(100m);

        Assert.True(result.Allowed);
    }

    // ---------- FR-19: velocity ----------
    [Fact]
    public async Task Velocity_SixthAttemptInAMinute_BlocksTheAccount()
    {
        for (var i = 0; i < 5; i++)
            Assert.True((await Evaluate(10m)).Allowed);

        var sixth = await Evaluate(10m);
        Assert.False(sixth.Allowed);
        Assert.Equal("VELOCITY_BLOCKED", sixth.ReasonCode);

        var seventh = await Evaluate(10m);
        Assert.Equal("ACCOUNT_BLOCKED", seventh.ReasonCode);
    }

    [Fact]
    public async Task Velocity_AfterTenMinutes_AccountIsAllowedAgain()
    {
        for (var i = 0; i < 6; i++)
            await Evaluate(10m);

        _clock.UtcNow = T0.AddMinutes(10).AddSeconds(1);
        var result = await Evaluate(10m);

        Assert.True(result.Allowed);
    }

    [Fact]
    public async Task Velocity_SlowAttempts_NeverTriggerTheBlock()
    {
        for (var i = 0; i < 10; i++)
        {
            _clock.UtcNow = T0.AddSeconds(i * 30);
            Assert.True((await Evaluate(10m)).Allowed);
        }
    }

    [Fact]
    public async Task Velocity_ReplayOfTheSameReference_IsNotCounted()
    {
        for (var i = 0; i < 10; i++)
            Assert.True((await Evaluate(10m, "same-reference")).Allowed);
    }

    // ---------- FR-30: daily limit ----------
    [Fact]
    public async Task DailyLimit_Basic_StopsAboveFiveThousand()
    {
        GivenAccount(VerificationLevel.Basic);

        Assert.True((await Evaluate(3000m)).Allowed);
        Assert.True((await Evaluate(2000m)).Allowed);   // exactly 5,000 in total is allowed

        var third = await Evaluate(5m);
        Assert.False(third.Allowed);
        Assert.Equal("DAILY_LIMIT_EXCEEDED", third.ReasonCode);
    }

    [Fact]
    public async Task DailyLimit_Verified_StopsAboveThirtyThousand()
    {
        for (var i = 0; i < 3; i++)
            Assert.True((await Evaluate(10000m)).Allowed);   // 30,000 in total is allowed

        var fourth = await Evaluate(5m);
        Assert.Equal("DAILY_LIMIT_EXCEEDED", fourth.ReasonCode);
    }

    [Fact]
    public async Task DailyLimit_ReleasingAReservation_FreesTheAmount()
    {
        GivenAccount(VerificationLevel.Basic);

        Assert.True((await Evaluate(5000m, "p1")).Allowed);
        Assert.False((await Evaluate(100m, "p2")).Allowed);

        await _fraud.ReleaseReservationAsync("p1");

        Assert.True((await Evaluate(100m, "p3")).Allowed);
    }

    [Fact]
    public async Task DailyLimit_SameReferenceTwice_ReservesOnlyOnce()
    {
        GivenAccount(VerificationLevel.Basic);

        Assert.True((await Evaluate(5000m, "p1")).Allowed);
        Assert.True((await Evaluate(5000m, "p1")).Allowed);   // a replay, not a second reservation

        Assert.False((await Evaluate(5m, "p2")).Allowed);     // the first 5,000 is still reserved
    }

    [Fact]
    public async Task DailyLimit_BusinessDayChangesAtCairoMidnight()
    {
        GivenAccount(VerificationLevel.Basic);

        _clock.UtcNow = new DateTime(2026, 12, 16, 21, 30, 0, DateTimeKind.Utc);   // 23:30 in Cairo
        Assert.True((await Evaluate(5000m, "p1")).Allowed);

        _clock.UtcNow = new DateTime(2026, 12, 16, 21, 45, 0, DateTimeKind.Utc);   // same Cairo day
        Assert.False((await Evaluate(100m, "p2")).Allowed);

        _clock.UtcNow = new DateTime(2026, 12, 16, 22, 30, 0, DateTimeKind.Utc);   // 00:30, new Cairo day
        Assert.True((await Evaluate(5000m, "p3")).Allowed);
    }

    [Fact]
    public void DailyLimit_ConcurrentReservations_NeverExceedTheLimit()
    {
        var store = new InMemoryDailyLimitStore();
        var customer = Guid.NewGuid();
        var day = new DateOnly(2026, 12, 16);
        var accepted = 0;

        Parallel.For(0, 20, i =>
        {
            if (store.TryReserve(customer, day, $"p{i}", 1000m, 5000m))
                Interlocked.Increment(ref accepted);
        });

        Assert.Equal(5, accepted);   // 20 requests race for 5,000: exactly five fit
    }
}