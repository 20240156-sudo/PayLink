using System.Text.Json;
using PayLink.Wallet.Application.Fees;
using PayLink.Wallet.Contracts;

namespace PayLink.Wallet.Tests;

public class FakeCatalog : IBillerCatalog
{
    private readonly Dictionary<Guid, BillerServiceInfo> _services = new();

    public void AddService(Guid serviceId, string category)
        => _services[serviceId] = new BillerServiceInfo(serviceId, Guid.NewGuid(), "svc", category,
            true, true, 5m, 10000m, new List<string>());

    public Task<BillerInfo?> GetBillerAsync(Guid billerId) => Task.FromResult<BillerInfo?>(null);

    public Task<BillerServiceInfo?> GetServiceAsync(Guid serviceId)
        => Task.FromResult(_services.TryGetValue(serviceId, out var s) ? s : null);

    public Task<IReadOnlyList<BillerServiceInfo>> GetServicesForBillerAsync(Guid billerId)
        => Task.FromResult<IReadOnlyList<BillerServiceInfo>>(new List<BillerServiceInfo>());
}

public class FeeTests
{
    private static readonly DateTime Now = new(2026, 12, 16, 12, 0, 0, DateTimeKind.Utc);

    // The price list: this is what appsettings.json will contain
    private const string ConfigJson = """
    {
      "Default": { "Type": "Flat", "Amount": 2.50 },
      "Rules": [
        { "Category": "Electricity", "Type": "Flat", "Amount": 2.50 },
        { "Category": "Water", "Type": "Flat", "Amount": 2.50 },
        { "Category": "MobileTopUp", "Type": "Percentage", "Rate": 0.015, "Min": 1.00 },
        { "Category": "Internet", "Type": "Tiered", "Tiers": [ { "UpTo": 200, "Fee": 2.00 }, { "Fee": 4.00 } ] }
      ],
      "Promotions": []
    }
    """;

    private static FeeEngine EngineFromConfig()
    {
        var options = JsonSerializer.Deserialize<FeeOptions>(ConfigJson,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        return FeeEngineFactory.Create(options);
    }

    private static FeeRequest Request(Guid biller, decimal amount, DateTime? at = null)
        => new(biller, Guid.NewGuid(), amount, at ?? Now);

    // ---- single strategies ----
    [Fact]
    public void Flat_ReturnsSameFeeForAnyAmount()
    {
        var s = new FlatFeeStrategy(2.50m);
        Assert.Equal(2.50m, s.Calculate(10m));
        Assert.Equal(2.50m, s.Calculate(9000m));
    }

    [Theory]
    [InlineData(100.37, 1.51)]   // 1.50555 -> 1.51
    [InlineData(200, 3.00)]
    [InlineData(33.33, 1.00)]    // 0.49995 -> 0.50 -> minimum 1.00
    [InlineData(50, 1.00)]       // 0.75 -> minimum 1.00
    public void Percentage_MobileTopUpRule(decimal amount, decimal expectedFee)
    {
        var s = new PercentageFeeStrategy(0.015m, 1m, decimal.MaxValue);
        Assert.Equal(expectedFee, s.Calculate(amount));
    }

    [Fact]
    public void Percentage_AboveMaximum_UsesMaximum()
    {
        var s = new PercentageFeeStrategy(0.01m, 1m, 10m);
        Assert.Equal(10.00m, s.Calculate(5000m));
    }

    [Theory]
    [InlineData(1, 2.00)]
    [InlineData(200, 2.00)]      // exactly 200 -> lower tier
    [InlineData(200.01, 4.00)]
    [InlineData(5000, 4.00)]
    public void Tiered_InternetRule(decimal amount, decimal expectedFee)
    {
        var s = new TieredFeeStrategy(new[] { (200m, 2m), (decimal.MaxValue, 4m) });
        Assert.Equal(expectedFee, s.Calculate(amount));
    }

    // ---- engine built from configuration ----
    [Theory]
    [InlineData("Electricity", 100, 2.50)]
    [InlineData("Water", 100, 2.50)]
    [InlineData("MobileTopUp", 100.37, 1.51)]
    [InlineData("MobileTopUp", 33.33, 1.00)]
    [InlineData("Internet", 200, 2.00)]
    [InlineData("Internet", 200.01, 4.00)]
    public void Engine_FromConfig_FollowsTheBriefExamples(string category, decimal amount, decimal expectedFee)
    {
        var result = EngineFromConfig().Calculate(category, Request(Guid.NewGuid(), amount));
        Assert.Equal(expectedFee, result.Fee);
    }

    [Fact]
    public void Engine_ReportsWhichRuleWasApplied()
    {
        var result = EngineFromConfig().Calculate("MobileTopUp", Request(Guid.NewGuid(), 100m));
        Assert.Equal("PERCENTAGE", result.RuleApplied);
    }

    [Fact]
    public void Engine_UnknownCategory_UsesDefaultRule()
    {
        var result = EngineFromConfig().Calculate("Gas", Request(Guid.NewGuid(), 100m));
        Assert.Equal(2.50m, result.Fee);
        Assert.Equal("FLAT", result.RuleApplied);
    }

    // ---- promotions ----
    [Fact]
    public void Promotion_InsideDates_FeeIsZero()
    {
        var biller = Guid.NewGuid();
        var engine = EngineFromConfig();
        engine.AddPromotion(new Promotion(biller, Now.AddDays(-1), Now.AddDays(1)));

        var result = engine.Calculate("Electricity", Request(biller, 100m));

        Assert.Equal(0m, result.Fee);
        Assert.Equal("PROMOTION", result.RuleApplied);
    }

    [Theory]
    [InlineData(-2)]   // before the promotion
    [InlineData(2)]    // after the promotion
    public void Promotion_OutsideDates_NormalFeeApplies(int daysFromNow)
    {
        var biller = Guid.NewGuid();
        var engine = EngineFromConfig();
        engine.AddPromotion(new Promotion(biller, Now.AddDays(-1), Now.AddDays(1)));

        var result = engine.Calculate("Electricity", Request(biller, 100m, Now.AddDays(daysFromNow)));

        Assert.Equal(2.50m, result.Fee);
    }

    [Fact]
    public void Promotion_OtherBiller_DoesNotApply()
    {
        var engine = EngineFromConfig();
        engine.AddPromotion(new Promotion(Guid.NewGuid(), Now.AddDays(-1), Now.AddDays(1)));

        var result = engine.Calculate("Electricity", Request(Guid.NewGuid(), 100m));

        Assert.Equal(2.50m, result.Fee);
    }

    // ---- the adapter A will call ----
    [Fact]
    public async Task Calculator_LooksUpCategoryFromCatalog()
    {
        var serviceId = Guid.NewGuid();
        var catalog = new FakeCatalog();
        catalog.AddService(serviceId, "MobileTopUp");
        var calculator = new PaymentFeeCalculator(EngineFromConfig(), catalog);

        var result = await calculator.CalculateAsync(new FeeRequest(Guid.NewGuid(), serviceId, 100.37m, Now));

        Assert.Equal(1.51m, result.Fee);
    }
}