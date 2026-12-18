using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PayLink.API.Billers;
using PayLink.API.Notifications;
using PayLink.API.PaymentCore.Application.Abstractions;
using PayLink.API.PaymentCore.Domain;
using PayLink.API.PaymentCore.Infrastructure;
using WalletBiller = PayLink.Wallet.Contracts.BillerInfo;
using WalletBillerCatalog = PayLink.Wallet.Contracts.IBillerCatalog;
using WalletBillerService = PayLink.Wallet.Contracts.BillerServiceInfo;
using WalletCommissionRequest = PayLink.Wallet.Contracts.CommissionRequest;
using WalletCommissionResult = PayLink.Wallet.Contracts.CommissionResult;
using WalletCommissionStatus = PayLink.Wallet.Contracts.CommissionStatus;
using WalletFeeCalculator = PayLink.Wallet.Contracts.IPaymentFeeCalculator;
using WalletFeeRequest = PayLink.Wallet.Contracts.FeeRequest;
using WalletFeeResult = PayLink.Wallet.Contracts.FeeResult;
using WalletFraudChecker = PayLink.Wallet.Contracts.IPaymentFraudChecker;
using WalletFraudCheckRequest = PayLink.Wallet.Contracts.FraudCheckRequest;
using WalletFraudResult = PayLink.Wallet.Contracts.FraudResult;
using WalletGateway = PayLink.Wallet.Contracts.IWalletPaymentGateway;
using WalletHoldRequest = PayLink.Wallet.Contracts.HoldRequest;
using WalletHoldResult = PayLink.Wallet.Contracts.HoldResult;
using WalletHoldStatus = PayLink.Wallet.Contracts.HoldStatus;
using WalletReleaseRequest = PayLink.Wallet.Contracts.ReleaseRequest;
using WalletReleaseResult = PayLink.Wallet.Contracts.ReleaseResult;
using WalletReleaseStatus = PayLink.Wallet.Contracts.ReleaseStatus;
using WalletSettleRequest = PayLink.Wallet.Contracts.SettleRequest;
using WalletSettleResult = PayLink.Wallet.Contracts.SettleResult;
using WalletSettleStatus = PayLink.Wallet.Contracts.SettleStatus;
using PaymentBillerRequest = PayLink.API.PaymentCore.Application.Abstractions.BillerPaymentRequest;

namespace PayLink.Tests.PaymentCore.Infrastructure;

public class PaymentCoreServiceAdaptersTests
{
    [Fact]
    public async Task PaymentLookup_ResolvesExistingGuidFormatsAndBillerReference_AndRejectsUnknown()
    {
        var repository = new InMemoryPaymentRepository();
        var payment = new Payment(100m, "EGP");
        payment.SetBillerReference("TOPUP-REF-1");
        await repository.AddAsync(payment);

        using var provider = BuildProvider(repository, new RecordingWallet(), new RecordingFraud());
        var lookup = new PaymentCorePaymentLookup(provider.GetRequiredService<IServiceScopeFactory>());

        Assert.True(await lookup.ExistsAsync(payment.Id.ToString("N")));
        Assert.True(await lookup.ExistsAsync(payment.Id.ToString("D")));
        Assert.True(await lookup.ExistsAsync("TOPUP-REF-1"));
        Assert.False(await lookup.ExistsAsync("UNKNOWN-REF"));
        Assert.False(await lookup.ExistsAsync("   "));
    }

    [Fact]
    public async Task BillerOutcomeSink_UnknownPayment_ConfirmedThenDuplicateCallback_SettlesOnce()
    {
        var repository = new InMemoryPaymentRepository();
        var wallet = new RecordingWallet();
        var fraud = new RecordingFraud();
        var publisher = new RecordingPublisher();
        var payment = await SeedPaymentAsync(repository, PaymentStatus.Unknown);

        using var provider = BuildProvider(repository, wallet, fraud, publisher);
        var sink = new PaymentCoreBillerOutcomeSink(
            provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<PaymentCoreBillerOutcomeSink>.Instance);

        var billerResult = new BillerResult(BillerResultStatus.Confirmed, BillerReference: "CB-TX-1");
        await sink.OnFinalResultAsync(payment.Id.ToString("N"), billerResult);
        await sink.OnFinalResultAsync(payment.Id.ToString("N"), billerResult);

        var saved = await repository.GetByIdAsync(payment.Id);
        Assert.Equal(PaymentStatus.Completed, saved!.Status);
        Assert.Equal("CB-TX-1", saved.BillerReference);
        Assert.Equal(1, wallet.SettleCalls);
        Assert.Equal(0, wallet.ReleaseCalls);
        Assert.Single(publisher.Published);
        Assert.Equal(PaymentOutcome.Completed, publisher.Published[0].Outcome);

        var history = await repository.GetHistoryAsync(payment.Id);
        Assert.Equal(PaymentStatus.Completed, history[^1].ToStatus);
        Assert.Equal("BILLER_CALLBACK", history[^1].ChangedBy);
    }

    [Fact]
    public async Task BillerOutcomeSink_UnknownPayment_RefusedThenDuplicateCallback_ReleasesOnce()
    {
        var repository = new InMemoryPaymentRepository();
        var wallet = new RecordingWallet();
        var fraud = new RecordingFraud();
        var publisher = new RecordingPublisher();
        var payment = await SeedPaymentAsync(repository, PaymentStatus.Unknown);

        using var provider = BuildProvider(repository, wallet, fraud, publisher);
        var sink = new PaymentCoreBillerOutcomeSink(
            provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<PaymentCoreBillerOutcomeSink>.Instance);

        var refused = new BillerResult(BillerResultStatus.Refused, BillerReference: "CB-REF-1", Reason: "Invalid number");
        await sink.OnFinalResultAsync(payment.Id.ToString("N"), refused);
        await sink.OnFinalResultAsync(payment.Id.ToString("N"), refused);

        var saved = await repository.GetByIdAsync(payment.Id);
        Assert.Equal(PaymentStatus.Refunded, saved!.Status);
        Assert.Equal(1, wallet.ReleaseCalls);
        Assert.Single(fraud.ReleasedReferences);
        Assert.Single(publisher.Published);
        Assert.Equal(PaymentOutcome.Failed, publisher.Published[0].Outcome);
        Assert.Equal("Invalid number", publisher.Published[0].Reason);
    }

    [Fact]
    public async Task BillerOutcomeSink_RefusedWhenReleaseFails_StaysFailed_ThenRetriesToRefunded()
    {
        var repository = new InMemoryPaymentRepository();
        var wallet = new RecordingWallet { ReleaseResult = new WalletOperationResult(false, "RELEASE_FAILED", "Down") };
        var fraud = new RecordingFraud();
        var payment = await SeedPaymentAsync(repository, PaymentStatus.SentToBiller);

        using var provider = BuildProvider(repository, wallet, fraud);
        var sink = new PaymentCoreBillerOutcomeSink(
            provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<PaymentCoreBillerOutcomeSink>.Instance);

        var refused = new BillerResult(BillerResultStatus.Refused, Reason: "Rejected by biller");
        await sink.OnFinalResultAsync(payment.Id.ToString("N"), refused);

        var afterFail = await repository.GetByIdAsync(payment.Id);
        Assert.Equal(PaymentStatus.Failed, afterFail!.Status);

        wallet.ReleaseResult = new WalletOperationResult(true);
        await sink.OnFinalResultAsync(payment.Id.ToString("N"), refused);

        var afterRetry = await repository.GetByIdAsync(payment.Id);
        Assert.Equal(PaymentStatus.Refunded, afterRetry!.Status);
        Assert.Equal(2, wallet.ReleaseCalls);
    }

    [Fact]
    public async Task BillerOutcomeSink_TimeoutFromSentToBiller_BecomesUnknown_WithoutRelease()
    {
        var repository = new InMemoryPaymentRepository();
        var wallet = new RecordingWallet();
        var fraud = new RecordingFraud();
        var payment = await SeedPaymentAsync(repository, PaymentStatus.SentToBiller);

        using var provider = BuildProvider(repository, wallet, fraud);
        var sink = new PaymentCoreBillerOutcomeSink(
            provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<PaymentCoreBillerOutcomeSink>.Instance);

        await sink.OnFinalResultAsync(payment.Id.ToString("N"), new BillerResult(BillerResultStatus.Timeout));

        var saved = await repository.GetByIdAsync(payment.Id);
        Assert.Equal(PaymentStatus.Unknown, saved!.Status);
        Assert.Equal(0, wallet.ReleaseCalls);
        Assert.Equal(0, wallet.SettleCalls);
    }

    [Fact]
    public async Task BillerOutcomeSink_SettlementFailure_MovesSentToBillerToUnknown()
    {
        var repository = new InMemoryPaymentRepository();
        var wallet = new RecordingWallet { SettleResult = new WalletOperationResult(false, "SETTLE_FAIL", "Err") };
        var payment = await SeedPaymentAsync(repository, PaymentStatus.SentToBiller);

        using var provider = BuildProvider(repository, wallet, new RecordingFraud());
        var sink = new PaymentCoreBillerOutcomeSink(
            provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<PaymentCoreBillerOutcomeSink>.Instance);

        await sink.OnFinalResultAsync(payment.Id.ToString("N"), new BillerResult(BillerResultStatus.Confirmed));

        var saved = await repository.GetByIdAsync(payment.Id);
        Assert.Equal(PaymentStatus.Unknown, saved!.Status);
        Assert.Equal(0, wallet.ReleaseCalls);
    }

    [Fact]
    public async Task BillerOutcomeSink_UnknownPaymentReference_AndAccepted_AreIgnoredSafely()
    {
        var repository = new InMemoryPaymentRepository();
        var wallet = new RecordingWallet();
        var payment = await SeedPaymentAsync(repository, PaymentStatus.SentToBiller);

        using var provider = BuildProvider(repository, wallet, new RecordingFraud());
        var sink = new PaymentCoreBillerOutcomeSink(
            provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<PaymentCoreBillerOutcomeSink>.Instance);

        await sink.OnFinalResultAsync("NO-SUCH-PAYMENT", new BillerResult(BillerResultStatus.Confirmed));
        await sink.OnFinalResultAsync(payment.Id.ToString("N"), new BillerResult(BillerResultStatus.Accepted));

        var saved = await repository.GetByIdAsync(payment.Id);
        Assert.Equal(PaymentStatus.SentToBiller, saved!.Status);
        Assert.Equal(0, wallet.SettleCalls);
        Assert.Equal(0, wallet.ReleaseCalls);
    }

    [Fact]
    public async Task HardCase8_PaymentCoreBillerAdapter_SupportsNewlyRegisteredBillerAdapter()
    {
        var billerId = Guid.NewGuid();
        var serviceId = Guid.NewGuid();
        var catalog = new FakeCatalog(
            new WalletBiller(billerId, "GASCO", "GasCo", "REST", true),
            new WalletBillerService(serviceId, billerId, "Gas Bill", "Gas", false, true, 5m, 5000m, ["gasAccount"]));
        var factory = new BillerAdapterFactory([new CustomGasCoAdapter()]);
        var adapter = new PaymentCoreBillerAdapter(factory, catalog);

        var result = await adapter.PayAsync(new PaymentBillerRequest(
            Guid.NewGuid(),
            serviceId,
            "GASCO",
            120.00m,
            "EGP",
            new Dictionary<string, string> { ["gasAccount"] = "GAS-44" }));

        Assert.Equal(BillerPaymentStatus.Completed, result.Status);
        Assert.Equal("GASCO-REF-99", result.BillerReference);
    }

    [Fact]
    public async Task FraudFeeAndWalletAdapters_MapContractsCorrectly()
    {
        var customerId = Guid.NewGuid();
        var billerId = Guid.NewGuid();
        var serviceId = Guid.NewGuid();
        var walletId = Guid.NewGuid();
        var payment = new Payment(customerId, serviceId, "GASCO", 100m, 2.5m, 102.5m, "EGP");
        var repo = new InMemoryPaymentRepository();
        await repo.AddAsync(payment);

        var walletFraud = new FakeWalletFraud();
        var fraudAdapter = new PaymentCoreFraudAdapter(walletFraud);
        var fraudRes = await fraudAdapter.EvaluateAsync(customerId, serviceId, payment.Id, 100m);
        Assert.True(fraudRes.IsApproved);
        await fraudAdapter.ReleaseReservationAsync(payment.Id.ToString("N"));
        Assert.Equal(payment.Id.ToString("N"), walletFraud.LastReleasedReference);

        var catalog = new FakeCatalog(
            new WalletBiller(billerId, "GASCO", "GasCo", "REST", true),
            new WalletBillerService(serviceId, billerId, "Gas Bill", "Gas", false, true, 5m, 5000m, ["gasAccount"]));
        var factory = new BillerAdapterFactory([new CustomGasCoAdapter()]);
        var feeAdapter = new PaymentCoreFeeAdapter(new FakeWalletFees(), catalog, factory);
        var feeRes = await feeAdapter.CalculateAsync(serviceId, "GASCO", 100m);
        Assert.Equal(2.50m, feeRes.FeeAmount);
        Assert.Equal(102.50m, feeRes.TotalAmount);

        var walletAdapter = new PaymentCoreWalletAdapter(new FakeWalletGateway(walletId), repo);
        Assert.True((await walletAdapter.HoldFundsAsync(customerId, payment.Id, 102.5m, "EGP")).Succeeded);
        Assert.True((await walletAdapter.SettleFundsAsync(payment.Id)).Succeeded);
        Assert.True((await walletAdapter.ReleaseFundsAsync(payment.Id)).Succeeded);
    }

    private static async Task<Payment> SeedPaymentAsync(InMemoryPaymentRepository repository, PaymentStatus status)
    {
        var payment = new Payment(Guid.NewGuid(), Guid.NewGuid(), "TOPUPNET", 50m, 1m, 51m, "EGP");
        await repository.AddAsync(payment);
        payment.TransitionTo(PaymentStatus.FundsHeld);
        await repository.UpdateAsync(payment, "SYSTEM", "Held");
        payment.TransitionTo(PaymentStatus.SentToBiller);
        await repository.UpdateAsync(payment, "SYSTEM", "Sent");
        if (status == PaymentStatus.Unknown)
        {
            payment.TransitionTo(PaymentStatus.Unknown);
            await repository.UpdateAsync(payment, "SYSTEM", "Pending");
        }
        return payment;
    }

    private static ServiceProvider BuildProvider(
        IPaymentRepository repository,
        IWalletPaymentGateway wallet,
        IPaymentFraudChecker fraud,
        IPaymentEventPublisher? publisher = null)
    {
        var services = new ServiceCollection();
        services.AddScoped(_ => repository);
        services.AddScoped(_ => wallet);
        services.AddScoped(_ => fraud);
        services.AddScoped<IPaymentEventPublisher>(_ => publisher ?? new RecordingPublisher());
        return services.BuildServiceProvider();
    }

    private sealed class RecordingWallet : IWalletPaymentGateway
    {
        public int SettleCalls { get; private set; }
        public int ReleaseCalls { get; private set; }
        public WalletOperationResult SettleResult { get; set; } = new(true);
        public WalletOperationResult ReleaseResult { get; set; } = new(true);

        public Task<WalletOperationResult> HoldFundsAsync(Guid customerId, Guid paymentId, decimal amount, string currency, CancellationToken cancellationToken = default)
            => Task.FromResult(new WalletOperationResult(true));

        public Task<WalletOperationResult> ReleaseFundsAsync(Guid paymentId, CancellationToken cancellationToken = default)
        {
            ReleaseCalls++;
            return Task.FromResult(ReleaseResult);
        }

        public Task<WalletOperationResult> SettleFundsAsync(Guid paymentId, CancellationToken cancellationToken = default)
        {
            SettleCalls++;
            return Task.FromResult(SettleResult);
        }
    }

    private sealed class RecordingFraud : IPaymentFraudChecker
    {
        public List<string> ReleasedReferences { get; } = [];

        public Task<FraudCheckResult> EvaluateAsync(Guid customerId, decimal amount, CancellationToken cancellationToken = default)
            => Task.FromResult(new FraudCheckResult(true));

        public Task ReleaseReservationAsync(string paymentReference, CancellationToken cancellationToken = default)
        {
            ReleasedReferences.Add(paymentReference);
            return Task.CompletedTask;
        }
    }

    private sealed class RecordingPublisher : IPaymentEventPublisher
    {
        public List<PaymentFinished> Published { get; } = [];

        public Task PublishAsync(PaymentFinished payment, CancellationToken ct = default)
        {
            Published.Add(payment);
            return Task.CompletedTask;
        }
    }

    private sealed class CustomGasCoAdapter : IBillerAdapter
    {
        public string BillerCode => "GASCO";

        public Task<BillerResult> PayAsync(PayLink.API.Billers.BillerPaymentRequest request, CancellationToken ct = default)
            => Task.FromResult(new BillerResult(BillerResultStatus.Confirmed, BillerReference: "GASCO-REF-99"));

        public Task<BillerResult> CheckStatusAsync(string paymentReference, CancellationToken ct = default)
            => Task.FromResult(new BillerResult(BillerResultStatus.Confirmed, BillerReference: "GASCO-REF-99"));
    }

    private sealed class FakeCatalog(WalletBiller biller, WalletBillerService service) : WalletBillerCatalog
    {
        public Task<WalletBiller?> GetBillerAsync(Guid billerId)
            => Task.FromResult<WalletBiller?>(billerId == biller.Id ? biller : null);

        public Task<WalletBillerService?> GetServiceAsync(Guid serviceId)
            => Task.FromResult<WalletBillerService?>(serviceId == service.Id ? service : null);

        public Task<IReadOnlyList<WalletBillerService>> GetServicesForBillerAsync(Guid billerId)
            => Task.FromResult<IReadOnlyList<WalletBillerService>>(billerId == biller.Id ? [service] : []);
    }

    private sealed class FakeWalletFraud : WalletFraudChecker
    {
        public string? LastReleasedReference { get; private set; }

        public Task<WalletFraudResult> EvaluateAsync(WalletFraudCheckRequest request)
            => Task.FromResult(new WalletFraudResult(true, null));

        public Task ReleaseReservationAsync(string paymentReference)
        {
            LastReleasedReference = paymentReference;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeWalletFees : WalletFeeCalculator
    {
        public Task<WalletFeeResult> CalculateAsync(WalletFeeRequest request)
            => Task.FromResult(new WalletFeeResult(2.50m, "FIXED"));
    }

    private sealed class FakeWalletGateway(Guid walletId) : WalletGateway
    {
        public Task<WalletHoldResult> HoldFundsAsync(WalletHoldRequest request)
            => Task.FromResult(new WalletHoldResult(WalletHoldStatus.Held));

        public Task<WalletReleaseResult> ReleaseHoldAsync(WalletReleaseRequest request)
            => Task.FromResult(new WalletReleaseResult(WalletReleaseStatus.Released, true));

        public Task<WalletSettleResult> SettleHoldAsync(WalletSettleRequest request)
            => Task.FromResult(new WalletSettleResult(WalletSettleStatus.Settled));

        public Task<WalletCommissionResult> CreditCommissionAsync(WalletCommissionRequest request)
            => Task.FromResult(new WalletCommissionResult(WalletCommissionStatus.NoCommission, 0m));

        public Task<Guid?> GetWalletIdAsync(Guid customerId)
            => Task.FromResult<Guid?>(walletId);
    }
}
