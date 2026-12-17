using PayLink.Wallet.Contracts;

namespace PayLink.Wallet.Application.Fees;

public interface IFeeStrategy
{
    string Name { get; }
    decimal Calculate(decimal billAmount);
}

public class FlatFeeStrategy : IFeeStrategy
{
    private readonly decimal _fee;
    public FlatFeeStrategy(decimal fee) => _fee = fee;
    public string Name => "FLAT";
    public decimal Calculate(decimal billAmount) => _fee;
}

// rate of the bill, rounded half-up to 2 places, then kept between min and max
public class PercentageFeeStrategy : IFeeStrategy
{
    private readonly decimal _rate, _min, _max;
    public PercentageFeeStrategy(decimal rate, decimal min, decimal max)
    {
        _rate = rate; _min = min; _max = max;
    }
    public string Name => "PERCENTAGE";
    public decimal Calculate(decimal billAmount)
    {
        var fee = Math.Round(billAmount * _rate, 2, MidpointRounding.AwayFromZero);
        return Math.Clamp(fee, _min, _max);
    }
}

// first band whose limit is >= the bill wins (a bill exactly on the limit is in the lower band)
public class TieredFeeStrategy : IFeeStrategy
{
    private readonly List<(decimal UpTo, decimal Fee)> _tiers;
    public TieredFeeStrategy(IEnumerable<(decimal UpTo, decimal Fee)> tiers)
        => _tiers = tiers.OrderBy(t => t.UpTo).ToList();
    public string Name => "TIERED";
    public decimal Calculate(decimal billAmount)
    {
        foreach (var tier in _tiers)
            if (billAmount <= tier.UpTo) return tier.Fee;
        return _tiers[^1].Fee;
    }
}

// a promotion makes the fee 0 for one biller between two dates
public record Promotion(Guid BillerId, DateTime StartUtc, DateTime EndUtc)
{
    public bool IsActiveAt(DateTime timeUtc) => timeUtc >= StartUtc && timeUtc <= EndUtc;
}

public class FeeEngine
{
    private readonly Dictionary<string, IFeeStrategy> _byCategory =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly List<Promotion> _promotions = new();
    private readonly IFeeStrategy _default;

    public FeeEngine(IFeeStrategy defaultStrategy) => _default = defaultStrategy;

    public void AddRule(string category, IFeeStrategy strategy) => _byCategory[category] = strategy;
    public void AddPromotion(Promotion promotion) => _promotions.Add(promotion);

    public FeeResult Calculate(string category, FeeRequest request)
    {
        // 1) an active promotion for this biller wins over everything
        if (_promotions.Any(p => p.BillerId == request.BillerId && p.IsActiveAt(request.AtTimeUtc)))
            return new FeeResult(0m, "PROMOTION");

        // 2) otherwise the rule for the service category, or the default rule
        var strategy = _byCategory.TryGetValue(category, out var found) ? found : _default;
        return new FeeResult(strategy.Calculate(request.BillAmount), strategy.Name);
    }
}

// ---- configuration (this is what appsettings.json will hold) ----
public class TierOptions
{
    public decimal? UpTo { get; set; }      // empty = no upper limit
    public decimal Fee { get; set; }
}

public class FeeRuleOptions
{
    public string Category { get; set; } = "";
    public string Type { get; set; } = "Flat";     // Flat | Percentage | Tiered
    public decimal Amount { get; set; }
    public decimal Rate { get; set; }
    public decimal Min { get; set; }
    public decimal? Max { get; set; }
    public List<TierOptions> Tiers { get; set; } = new();
}

public class PromotionOptions
{
    public Guid BillerId { get; set; }
    public DateTime StartUtc { get; set; }
    public DateTime EndUtc { get; set; }
}

public class FeeOptions
{
    public FeeRuleOptions Default { get; set; } = new();
    public List<FeeRuleOptions> Rules { get; set; } = new();
    public List<PromotionOptions> Promotions { get; set; } = new();
}

public static class FeeEngineFactory
{
    public static FeeEngine Create(FeeOptions options)
    {
        var engine = new FeeEngine(BuildStrategy(options.Default));
        foreach (var rule in options.Rules)
            engine.AddRule(rule.Category, BuildStrategy(rule));
        foreach (var p in options.Promotions)
            engine.AddPromotion(new Promotion(p.BillerId, p.StartUtc, p.EndUtc));
        return engine;
    }

    private static IFeeStrategy BuildStrategy(FeeRuleOptions o) => o.Type.ToUpperInvariant() switch
    {
        "FLAT" => new FlatFeeStrategy(o.Amount),
        "PERCENTAGE" => new PercentageFeeStrategy(o.Rate, o.Min, o.Max ?? decimal.MaxValue),
        "TIERED" => new TieredFeeStrategy(o.Tiers.Select(t => (t.UpTo ?? decimal.MaxValue, t.Fee))),
        _ => throw new InvalidOperationException($"Unknown fee rule type: {o.Type}")
    };
}

// ---- the adapter A calls: looks up the service category, then asks the engine ----
public class PaymentFeeCalculator : IPaymentFeeCalculator
{
    private readonly FeeEngine _engine;
    private readonly IBillerCatalog _catalog;

    public PaymentFeeCalculator(FeeEngine engine, IBillerCatalog catalog)
    {
        _engine = engine;
        _catalog = catalog;
    }

    public async Task<FeeResult> CalculateAsync(FeeRequest request)
    {
        var service = await _catalog.GetServiceAsync(request.ServiceId);
        return _engine.Calculate(service?.Category ?? "", request);
    }
}