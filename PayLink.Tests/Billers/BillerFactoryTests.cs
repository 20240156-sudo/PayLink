using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PayLink.API.Billers;

namespace PayLink.Tests.Billers;

public class BillerFactoryTests
{
    [Fact]
    public void For_ReturnsAdapterForBillerCode_IgnoringCase()
    {
        var factory = new BillerAdapterFactory(new[] { new FakeAdapter("ELECTROCO") });

        Assert.Equal("ELECTROCO", factory.For("electroco").BillerCode);
    }

    [Fact]
    public void For_UnknownBiller_Throws()
    {
        var factory = new BillerAdapterFactory(new[] { new FakeAdapter("ELECTROCO") });

        Assert.Throws<UnknownBillerException>(() => factory.For("NOPE"));
    }

    // Hard case 8: a new biller is only a new adapter; the factory code does not change.
    [Fact]
    public void NewBiller_IsUsableWithoutChangingFactory()
    {
        var factory = new BillerAdapterFactory(new IBillerAdapter[] { new FakeAdapter("ELECTROCO"), new FakeAdapter("NEWCO") });

        Assert.Equal("NEWCO", factory.For("NEWCO").BillerCode);
    }

    [Fact]
    public void AddBillers_FindsAllThreeBillerModulesFromConfiguration()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Billers:Retry:OffsetsMinutes:0"] = "1",
            ["Billers:Retry:OffsetsMinutes:1"] = "5",
            ["Billers:Retry:OffsetsMinutes:2"] = "15",
            ["Billers:ElectroCo:BaseUrl"] = "http://electroco.test/",
            ["Billers:ElectroCo:TimeoutSeconds"] = "10",
            ["Billers:ElectroCo:SigningSecret"] = "test-secret",
            ["Billers:AquaCo:BaseUrl"] = "http://aquaco.test/",
            ["Billers:AquaCo:TimeoutSeconds"] = "10",
            ["Billers:TopUpNet:BaseUrl"] = "http://topupnet.test/",
            ["Billers:TopUpNet:TimeoutSeconds"] = "10",
            ["Billers:TopUpNet:CallbackUrl"] = "http://paylink.test/api/billers/topupnet/callback"
        }).Build();
        var services = new ServiceCollection();
        services.AddLogging();

        services.AddBillers(config);
        var factory = services.BuildServiceProvider().GetRequiredService<BillerAdapterFactory>();

        Assert.Equal("ELECTROCO", factory.For("ELECTROCO").BillerCode);
        Assert.Equal("AQUACO", factory.For("AQUACO").BillerCode);
        Assert.Equal("TOPUPNET", factory.For("TOPUPNET").BillerCode);
    }
}
