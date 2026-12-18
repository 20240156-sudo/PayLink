using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PayLink.API.Billers;
using PayLink.API.Notifications;
using PayLink.API.PaymentCore.Application;
using PayLink.API.PaymentCore.Application.Abstractions;
using PayLink.API.PaymentCore.Application.Contracts;
using PayLink.API.PaymentCore.Application.Idempotency;
using PayLink.API.PaymentCore.Domain;
using PayLink.API.PaymentCore.Infrastructure;
using CoreBillerPaymentStatus = PayLink.API.PaymentCore.Application.Abstractions.BillerPaymentStatus;

namespace PayLink.Tests.Billers;

public class NewBillerTests
{
    // Hard Case 8: New biller adapter (GasCo) registered via IBillerModule and resolved through BillerAdapterFactory & BillerGateway.
    [Fact]
    public void GasCoModule_IsDiscoveredByAddBillers_AndResolvedByFactory()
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
            ["Billers:TopUpNet:CallbackUrl"] = "http://paylink.test/api/billers/topupnet/callback",
            ["Billers:GasCo:BaseUrl"] = "http://gasco.test/",
            ["Billers:GasCo:TimeoutSeconds"] = "10"
        }).Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddBillers(config);

        var provider = services.BuildServiceProvider();
        var factory = provider.GetRequiredService<BillerAdapterFactory>();

        var adapter = factory.For("GASCO");
        Assert.IsType<GasCoAdapter>(adapter);
        Assert.Equal("GASCO", adapter.BillerCode);
    }

    [Fact]
    public async Task GasCoAdapter_WorksThroughUnchangedFactoryGatewayAndOrchestrator()
    {
        var gasHandler = StubHandler.Returning(
            StubHandler.Json("""{"status":"PAID","transactionId":"GAS-900"}"""));

        var gasAdapter = new GasCoAdapter(
            new HttpClient(gasHandler) { BaseAddress = new Uri("http://gasco.test/") },
            TimeSpan.FromSeconds(5));

        var factory = new BillerAdapterFactory([gasAdapter]);
        var gateway = new BillerGateway(factory);

        var orchestrator = new PaymentOrchestrator(
            new InMemoryPaymentRepository(),
            new IdempotencyService(new InMemoryIdempotencyStore()),
            new StubFraudChecker(),
            new StubFeeCalculator(),
            new StubWallet(),
            gateway,
            new StubPublisher());

        var request = new CreatePaymentRequest(
            Guid.NewGuid(),
            "GASCO",
            120m,
            "EGP",
            new Dictionary<string, string> { ["meterNumber"] = "GAS-MTR-42" })
        {
            BillerId = Guid.NewGuid(),
            ServiceId = Guid.NewGuid(),
            CustomerContact = "gas@example.com"
        };

        var result = await orchestrator.CreatePaymentAsync(request, "gasco-hardcase-8");

        Assert.True(result.Succeeded);
        Assert.Equal(PaymentStatus.Completed, result.Payment!.Status);
        Assert.Single(gasHandler.Calls);
    }

    [Fact]
    public async Task BillerGateway_MapsGasCoConfirmedResponse_ToCompleted()
    {
        var gasHandler = StubHandler.Returning(
            StubHandler.Json("""{"status":"PAID","transactionId":"GAS-101"}"""));

        var factory = new BillerAdapterFactory([
            new GasCoAdapter(
                new HttpClient(gasHandler) { BaseAddress = new Uri("http://gasco.test/") },
                TimeSpan.FromSeconds(5))
        ]);

        var gateway = new BillerGateway(factory);
        var result = await gateway.PayAsync(new PayLink.API.PaymentCore.Application.Abstractions.BillerPaymentRequest(
            Guid.NewGuid(),
            "GASCO",
            75m,
            "EGP",
            new Dictionary<string, string> { ["meterNumber"] = "MTR-77" }));

        Assert.Equal(CoreBillerPaymentStatus.Completed, result.Status);
        Assert.Equal("GAS-101", result.BillerReference);
    }

    [Fact]
    public async Task GasCoAdapter_HandlesRefusedTimeoutInvalidJsonAndCheckStatus()
    {
        var refusedHandler = StubHandler.Returning(
            StubHandler.Json("""{"status":"REFUSED","errorCode":"GC-01","reason":"Meter blocked"}"""));
        var refusedAdapter = new GasCoAdapter(
            new HttpClient(refusedHandler) { BaseAddress = new Uri("http://gasco.test/") },
            TimeSpan.FromSeconds(5));

        var refused = await refusedAdapter.CheckStatusAsync("PAY-GC-1");
        Assert.Equal(BillerResultStatus.Refused, refused.Status);
        Assert.Equal("GC-01", refused.ErrorCode);
        Assert.Equal("Meter blocked", refused.Reason);

        var httpErrHandler = StubHandler.Returning(
            StubHandler.Json("{}", System.Net.HttpStatusCode.BadGateway));
        var httpErrAdapter = new GasCoAdapter(
            new HttpClient(httpErrHandler) { BaseAddress = new Uri("http://gasco.test/") },
            TimeSpan.FromSeconds(5));
        Assert.Equal(BillerResultStatus.Timeout, (await httpErrAdapter.CheckStatusAsync("PAY-GC-2")).Status);

        var badJsonHandler = StubHandler.Returning(StubHandler.Json("not-json"));
        var badJsonAdapter = new GasCoAdapter(
            new HttpClient(badJsonHandler) { BaseAddress = new Uri("http://gasco.test/") },
            TimeSpan.FromSeconds(5));
        Assert.Equal(BillerResultStatus.Timeout, (await badJsonAdapter.PayAsync(
            new PayLink.API.Billers.BillerPaymentRequest("PAY-GC-3", "MTR-1", 50m))).Status);
    }

    [Fact]
    public async Task BillerGateway_MapsAcceptedTimeoutAndResolvesSubscriberIdentifiers()
    {
        var factory = new BillerAdapterFactory([
            new FakeAdapter("TOPUPNET", new BillerResult(BillerResultStatus.Accepted, BillerReference: "TN-ACC")),
            new FakeAdapter("ELECTROCO", new BillerResult(BillerResultStatus.Timeout, Reason: "Timed out"))
        ]);

        var gateway = new BillerGateway(factory);

        var pending = await gateway.PayAsync(new PayLink.API.PaymentCore.Application.Abstractions.BillerPaymentRequest(
            Guid.NewGuid(), "TOPUPNET", 50m, "EGP",
            new Dictionary<string, string> { ["phoneNumber"] = "01012345678" }));
        Assert.Equal(CoreBillerPaymentStatus.Pending, pending.Status);
        Assert.Equal("TN-ACC", pending.BillerReference);

        var timeout = await gateway.PayAsync(new PayLink.API.PaymentCore.Application.Abstractions.BillerPaymentRequest(
            Guid.NewGuid(), "ELECTROCO", 50m, "EGP",
            new Dictionary<string, string> { ["accountNo"] = "ACC-9" }));
        Assert.Equal(CoreBillerPaymentStatus.Timeout, timeout.Status);

        await Assert.ThrowsAsync<ArgumentException>(() => gateway.PayAsync(
            new PayLink.API.PaymentCore.Application.Abstractions.BillerPaymentRequest(
                Guid.NewGuid(), "ELECTROCO", 50m, "EGP",
                new Dictionary<string, string>())));
    }

    private sealed class StubFraudChecker : IPaymentFraudChecker
    {
        public Task<FraudCheckResult> EvaluateAsync(
            Guid customerId, Guid serviceId, Guid? agentId, string paymentReference, decimal amount,
            CancellationToken cancellationToken = default)
            => Task.FromResult(new FraudCheckResult(true));
    }

    private sealed class StubFeeCalculator : IPaymentFeeCalculator
    {
        public Task<FeeCalculationResult> CalculateAsync(
            Guid billerId, Guid serviceId, decimal amount, CancellationToken cancellationToken = default)
            => Task.FromResult(new FeeCalculationResult(2.50m, amount + 2.50m));
    }

    private sealed class StubWallet : IWalletPaymentGateway
    {
        public Task<WalletOperationResult> HoldFundsAsync(
            Guid customerId, Guid paymentId, decimal amount, string currency,
            CancellationToken cancellationToken = default)
            => Task.FromResult(new WalletOperationResult(true));

        public Task<WalletOperationResult> ReleaseFundsAsync(
            Guid paymentId, string reason, CancellationToken cancellationToken = default)
            => Task.FromResult(new WalletOperationResult(true));

        public Task<WalletOperationResult> SettleFundsAsync(
            Guid paymentId, decimal feeAmount, CancellationToken cancellationToken = default)
            => Task.FromResult(new WalletOperationResult(true));
    }

    private sealed class StubPublisher : IPaymentEventPublisher
    {
        public Task PublishAsync(PaymentFinished payment, CancellationToken ct = default)
            => Task.CompletedTask;
    }
}
