using PayLink.Wallet.Contracts;
using PayLink.Wallet.Domain;

namespace PayLink.Wallet.Application.Fraud;

// ---------- settings (the defaults are the brief's numbers) ----------
public class FraudOptions
{
    public decimal MinAmount { get; set; } = 5m;
    public decimal MaxAmount { get; set; } = 10_000m;
    public int VelocityMaxAttempts { get; set; } = 6;
    public TimeSpan VelocityWindow { get; set; } = TimeSpan.FromSeconds(60);
    public TimeSpan TemporaryBlockDuration { get; set; } = TimeSpan.FromMinutes(10);
    public decimal BasicDailyLimit { get; set; } = 5_000m;
    public decimal VerifiedDailyLimit { get; set; } = 30_000m;
    public string TimeZoneId { get; set; } = "Africa/Cairo";
}

// ---------- small ports the rules talk to ----------
public interface IClock
{
    DateTime UtcNow { get; }
}

public class SystemClock : IClock
{
    public DateTime UtcNow => DateTime.UtcNow;
}

// what the fraud rules need to know about an account
public record FraudAccount(Guid Id, VerificationLevel Level, AccountStatus Status, DateTime? BlockedUntil);

public interface IFraudAccountStore
{
    FraudAccount? Find(Guid customerId);
    void BlockTemporarily(Guid customerId, DateTime untilUtc);
}

public interface IVelocityTracker
{
    // records one NEW attempt and returns how many attempts the customer made inside the window
    int RecordAttempt(Guid customerId, string paymentReference, DateTime nowUtc, TimeSpan window);
}

public interface IDailyLimitStore
{
    // checks the limit AND reserves the amount in one atomic step
    bool TryReserve(Guid customerId, DateOnly businessDay, string paymentReference, decimal amount, decimal dailyLimit);
    void Release(string paymentReference);
}

// ---------- in-memory versions ----------
public class InMemoryVelocityTracker : IVelocityTracker
{
    private readonly object _lock = new();
    private readonly Dictionary<Guid, List<(string Reference, DateTime At)>> _attempts = new();

    public int RecordAttempt(Guid customerId, string paymentReference, DateTime nowUtc, TimeSpan window)
    {
        lock (_lock)
        {
            if (!_attempts.TryGetValue(customerId, out var list))
            {
                list = new List<(string Reference, DateTime At)>();
                _attempts[customerId] = list;
            }

            list.RemoveAll(a => a.At <= nowUtc - window);            // forget old attempts

            if (!list.Any(a => a.Reference == paymentReference))     // a replay is not a new attempt
                list.Add((paymentReference, nowUtc));

            return list.Count;
        }
    }
}

public class InMemoryDailyLimitStore : IDailyLimitStore
{
    private readonly object _lock = new();   // only one request at a time can check-and-reserve
    private readonly Dictionary<string, (Guid CustomerId, DateOnly Day, decimal Amount)> _reservations = new();

    public bool TryReserve(Guid customerId, DateOnly businessDay, string paymentReference,
        decimal amount, decimal dailyLimit)
    {
        lock (_lock)
        {
            if (_reservations.ContainsKey(paymentReference)) return true;   // already reserved: replay-safe

            var used = _reservations.Values
                .Where(r => r.CustomerId == customerId && r.Day == businessDay)
                .Sum(r => r.Amount);

            if (used + amount > dailyLimit) return false;

            _reservations[paymentReference] = (customerId, businessDay, amount);
            return true;
        }
    }

    public void Release(string paymentReference)
    {
        lock (_lock) { _reservations.Remove(paymentReference); }
    }
}

// ---------- the chain ----------
public class FraudContext
{
    public FraudContext(FraudCheckRequest request, DateTime nowUtc, int attemptsInWindow, FraudAccount? account)
    {
        Request = request;
        NowUtc = nowUtc;
        AttemptsInWindow = attemptsInWindow;
        Account = account;
    }

    public FraudCheckRequest Request { get; }
    public DateTime NowUtc { get; }
    public int AttemptsInWindow { get; }
    public FraudAccount? Account { get; }
}

public abstract class FraudHandler
{
    private FraudHandler? _next;

    // returns the NEXT handler so calls can be chained: a.SetNext(b).SetNext(c)
    public FraudHandler SetNext(FraudHandler next)
    {
        _next = next;
        return next;
    }

    public async Task<FraudResult> HandleAsync(FraudContext context)
    {
        var failure = await CheckAsync(context);        // null means "this rule passes"
        if (failure is not null) return failure;

        return _next is null
            ? new FraudResult(true, null)
            : await _next.HandleAsync(context);
    }

    protected abstract Task<FraudResult?> CheckAsync(FraudContext context);

    protected static FraudResult Reject(string reasonCode) => new(false, reasonCode);
}

// FR-18: the effective range = the global range narrowed by the service's own min/max
public class AmountRangeHandler : FraudHandler
{
    private readonly IBillerCatalog _catalog;
    private readonly FraudOptions _options;

    public AmountRangeHandler(IBillerCatalog catalog, FraudOptions options)
    {
        _catalog = catalog;
        _options = options;
    }

    protected override async Task<FraudResult?> CheckAsync(FraudContext context)
    {
        var min = _options.MinAmount;
        var max = _options.MaxAmount;

        var service = await _catalog.GetServiceAsync(context.Request.ServiceId);
        if (service is not null)
        {
            min = Math.Max(min, service.MinAmount);
            max = Math.Min(max, service.MaxAmount);
        }

        if (context.Request.BillAmount < min) return Reject("AMOUNT_BELOW_MIN");
        if (context.Request.BillAmount > max) return Reject("AMOUNT_ABOVE_MAX");
        return null;
    }
}

// FR-29: Blocked or TemporarilyBlocked accounts are rejected (a finished temporary block no longer counts)
public class BlockedAccountHandler : FraudHandler
{
    protected override Task<FraudResult?> CheckAsync(FraudContext context)
    {
        var account = context.Account;
        if (account is null)
            return Task.FromResult<FraudResult?>(Reject("ACCOUNT_NOT_FOUND"));

        var blocked = account.Status == AccountStatus.Blocked
            || (account.Status == AccountStatus.TemporarilyBlocked && account.BlockedUntil > context.NowUtc);

        return Task.FromResult<FraudResult?>(blocked ? Reject("ACCOUNT_BLOCKED") : null);
    }
}

// FR-19: the 6th new attempt inside 60 seconds blocks the account for 10 minutes
public class VelocityHandler : FraudHandler
{
    private readonly IFraudAccountStore _accounts;
    private readonly FraudOptions _options;

    public VelocityHandler(IFraudAccountStore accounts, FraudOptions options)
    {
        _accounts = accounts;
        _options = options;
    }

    protected override Task<FraudResult?> CheckAsync(FraudContext context)
    {
        if (context.AttemptsInWindow < _options.VelocityMaxAttempts)
            return Task.FromResult<FraudResult?>(null);

        _accounts.BlockTemporarily(context.Request.CustomerId, context.NowUtc + _options.TemporaryBlockDuration);
        return Task.FromResult<FraudResult?>(Reject("VELOCITY_BLOCKED"));
    }
}

// FR-30: daily total per customer (bill amount only, Africa/Cairo day). MUST be the last handler,
// because passing it reserves the amount.
public class DailyLimitHandler : FraudHandler
{
    private readonly IDailyLimitStore _limits;
    private readonly FraudOptions _options;
    private readonly TimeZoneInfo _zone;

    public DailyLimitHandler(IDailyLimitStore limits, FraudOptions options)
    {
        _limits = limits;
        _options = options;
        _zone = FindZone(options.TimeZoneId);
    }

    protected override Task<FraudResult?> CheckAsync(FraudContext context)
    {
        if (context.Account is null)
            return Task.FromResult<FraudResult?>(Reject("ACCOUNT_NOT_FOUND"));

        var limit = context.Account.Level == VerificationLevel.Verified
            ? _options.VerifiedDailyLimit
            : _options.BasicDailyLimit;

        var utc = DateTime.SpecifyKind(context.NowUtc, DateTimeKind.Utc);
        var businessDay = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utc, _zone));

        var reserved = _limits.TryReserve(context.Request.CustomerId, businessDay,
            context.Request.PaymentReference, context.Request.BillAmount, limit);

        return Task.FromResult<FraudResult?>(reserved ? null : Reject("DAILY_LIMIT_EXCEEDED"));
    }

    private static TimeZoneInfo FindZone(string id)
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.FindSystemTimeZoneById("Egypt Standard Time"); }
    }
}

// ---------- the service A calls ----------
public class FraudService : IPaymentFraudChecker
{
    private readonly FraudHandler _head;
    private readonly IFraudAccountStore _accounts;
    private readonly IVelocityTracker _velocity;
    private readonly IDailyLimitStore _limits;
    private readonly IClock _clock;
    private readonly FraudOptions _options;

    public FraudService(IBillerCatalog catalog, IFraudAccountStore accounts, IVelocityTracker velocity,
        IDailyLimitStore limits, IClock clock, FraudOptions options)
    {
        _accounts = accounts;
        _velocity = velocity;
        _limits = limits;
        _clock = clock;
        _options = options;

        // build the chain: range -> blocked -> velocity -> daily limit
        var range = new AmountRangeHandler(catalog, options);
        range.SetNext(new BlockedAccountHandler())
             .SetNext(new VelocityHandler(accounts, options))
             .SetNext(new DailyLimitHandler(limits, options));
        _head = range;
    }

    public async Task<FraudResult> EvaluateAsync(FraudCheckRequest request)
    {
        var now = _clock.UtcNow;

        // every NEW attempt counts for velocity, even one that an earlier rule rejects (FR-19)
        var attempts = _velocity.RecordAttempt(request.CustomerId, request.PaymentReference, now, _options.VelocityWindow);

        var context = new FraudContext(request, now, attempts, _accounts.Find(request.CustomerId));
        return await _head.HandleAsync(context);
    }

    public Task ReleaseReservationAsync(string paymentReference)
    {
        _limits.Release(paymentReference);
        return Task.CompletedTask;
    }
}