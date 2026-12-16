using PayLink.Wallet.Contracts;

namespace PayLink.Wallet.Application.Fees;

// The Strategy interface: every pricing mode answers the same question
public interface IFeeStrategy
{
    string Name { get; }
    decimal Calculate(decimal billAmount);
}

// Mode 1: same fee for every bill
public class FlatFeeStrategy : IFeeStrategy
{
    private readonly decimal _fee;
    public FlatFeeStrategy(decimal fee) => _fee = fee;
    public string Name => "FLAT";
    public decimal Calculate(decimal billAmount) => _fee;
}

// Mode 2: a percentage of the bill, kept between a minimum and a maximum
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

// Mode 3: price bands. First band whose limit is >= the bill wins.
// A bill above every limit pays the last band's fee.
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

// The engine: finds the rule for (biller, service), else uses the default
public class FeeEngine
{
    private readonly Dictionary<(Guid BillerId, Guid ServiceId), IFeeStrategy> _rules = new();
    private readonly IFeeStrategy _default;

    public FeeEngine(IFeeStrategy defaultStrategy) => _default = defaultStrategy;

    public void AddRule(Guid billerId, Guid serviceId, IFeeStrategy strategy)
        => _rules[(billerId, serviceId)] = strategy;

    public FeeResult Calculate(FeeRequest request)
    {
        var strategy = _rules.TryGetValue((request.BillerId, request.ServiceId), out var s)
            ? s : _default;
        return new FeeResult(strategy.Calculate(request.BillAmount), strategy.Name);
    }
}