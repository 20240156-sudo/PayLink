using System.Net;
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

    [Fact]
    public async Task FailureOfOneBiller_DoesNotAffectOtherBillers()
    {
        var electroHandler = StubHandler.Returning(
            StubHandler.Json("""{"status":"PAID","transaction_id":"EC-1"}"""));
        var aquaHandler = StubHandler.Returning(
            StubHandler.Xml("<PayResponse><Result>ERR</Result><Code>AQ-101</Code></PayResponse>", HttpStatusCode.ServiceUnavailable));
        var topupHandler = StubHandler.Returning(
            StubHandler.Json("""{"status":"accepted","transactionId":"TN-1"}""", HttpStatusCode.Accepted));

        var factory = new BillerAdapterFactory(new IBillerAdapter[]
        {
            new ElectroCoAdapter(new HttpClient(electroHandler)
                { BaseAddress = new Uri("http://electroco.test/") }, TimeSpan.FromSeconds(5), "test-secret"),
            new AquaCoAdapter(new HttpClient(aquaHandler)
                { BaseAddress = new Uri("http://aquaco.test/") }, TimeSpan.FromSeconds(5)),
            new TopUpNetAdapter(new HttpClient(topupHandler)
                { BaseAddress = new Uri("http://topupnet.test/") }, TimeSpan.FromSeconds(5),
                "http://paylink.test/api/billers/topupnet/callback")
        });

        var request = new BillerPaymentRequest("PAY-RESILIENCE-1", "SUB-123", 100m);

        var aquaResult = await factory.For("AQUACO").PayAsync(request);
        var electroResult = await factory.For("ELECTROCO").PayAsync(request);
        var topupResult = await factory.For("TOPUPNET").PayAsync(request);

        Assert.Equal(BillerResultStatus.Timeout, aquaResult.Status);
        Assert.Equal(BillerResultStatus.Confirmed, electroResult.Status);
        Assert.Equal(BillerResultStatus.Accepted, topupResult.Status);
        Assert.Single(electroHandler.Calls);
        Assert.Single(aquaHandler.Calls);
        Assert.Single(topupHandler.Calls);
    }
}
