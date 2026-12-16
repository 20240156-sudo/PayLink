using PayLink.Wallet.Application.Fees;
using PayLink.Wallet.Contracts;

namespace PayLink.Wallet.Tests;

public class FeeTests
{
    private static readonly DateTime Now = new(2026, 12, 16, 12, 0, 0, DateTimeKind.Utc);
    private static FeeRequest Request(Guid biller, Guid service, decimal amount)
        => new(biller, service, amount, Now);

    [Fact]
    public void Flat_ReturnsSameFeeForAnyAmount()
    {
        var s = new FlatFeeStrategy(3m);
        Assert.Equal(3m, s.Calculate(10m));
        Assert.Equal(3m, s.Calculate(9000m));
    }

    [Fact]
    public void Percentage_AppliesRate()
    {
        var s = new PercentageFeeStrategy(0.015m, 1m, 10m);
        Assert.Equal(3.00m, s.Calculate(200m));
    }

    [Fact]
    public void Percentage_BelowMinimum_UsesMinimum()
    {
        var s = new PercentageFeeStrategy(0.01m, 1m, 10m);
        Assert.Equal(1.00m, s.Calculate(50m));      // 0.50 -> raised to 1.00
    }

    [Fact]
    public void Percentage_AboveMaximum_UsesMaximum()
    {
        var s = new PercentageFeeStrategy(0.01m, 1m, 10m);
        Assert.Equal(10.00m, s.Calculate(5000m));   // 50.00 -> capped at 10.00
    }

    [Fact]
    public void Percentage_RoundsHalfUp()
    {
        var s = new PercentageFeeStrategy(0.015m, 0m, 100m);
        Assert.Equal(0.50m, s.Calculate(33.33m));   // 0.49995 -> 0.50
    }

    [Theory]
    [InlineData(100, 2)]
    [InlineData(101, 5)]
    [InlineData(500, 5)]
    [InlineData(501, 8)]   // above every band -> last band's fee
    public void Tiered_PicksTheRightBand(decimal amount, decimal expectedFee)
    {
        var s = new TieredFeeStrategy(new[] { (100m, 2m), (500m, 5m), (1000m, 8m) });
        Assert.Equal(expectedFee, s.Calculate(amount));
    }

    [Fact]
    public void Engine_UsesSpecificRule_WhenOneExists()
    {
        var biller = Guid.NewGuid();
        var service = Guid.NewGuid();
        var engine = new FeeEngine(new FlatFeeStrategy(5m));
        engine.AddRule(biller, service, new PercentageFeeStrategy(0.01m, 1m, 10m));

        var result = engine.Calculate(Request(biller, service, 200m));

        Assert.Equal(2.00m, result.Fee);
        Assert.Equal("PERCENTAGE", result.RuleApplied);
    }

    [Fact]
    public void Engine_UsesDefault_WhenNoRuleMatches()
    {
        var engine = new FeeEngine(new FlatFeeStrategy(5m));

        var result = engine.Calculate(Request(Guid.NewGuid(), Guid.NewGuid(), 200m));

        Assert.Equal(5m, result.Fee);
        Assert.Equal("FLAT", result.RuleApplied);
    }
}