using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PayLink.API.Billers;
using PayLink.API.Notifications;
using PayLink.API.PaymentCore.Application;
using PayLink.API.PaymentCore.Application.Abstractions;
using PayLink.API.PaymentCore.Domain;
using PayLink.API.PaymentCore.Infrastructure;

namespace PayLink.Tests.PaymentCore.Application;

public class PaymentBillerOutcomeSinkTests
{
    private static Payment CreateUnknownTopUpNetPayment(decimal feeAmount = 3.50m)
    {
        var payment = new Payment(
            100m,
            "EGP",
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "TOPUPNET",
            feeAmount,
            "topup@example.com");

        payment.TransitionTo(PaymentStatus.FundsHeld);
        payment.TransitionTo(PaymentStatus.SentToBiller);
        payment.TransitionTo(PaymentStatus.Unknown);
        return payment;
    }

    private static (
        ServiceProvider Provider,
        InMemoryPaymentRepository Repo,
        StubWallet Wallet,
        StubPublisher Publisher,
        RepositoryPaymentLookup Lookup,
        PaymentBillerOutcomeSink Sink) BuildHarness()
    {
        var repo = new InMemoryPaymentRepository();
        var wallet = new StubWallet();
        var publisher = new StubPublisher();

        var services = new ServiceCollection();
        services.AddSingleton<IPaymentRepository>(repo);
        services.AddSingleton<IWalletPaymentGateway>(wallet);
        services.AddSingleton<IPaymentEventPublisher>(publisher);

        var provider = services.BuildServiceProvider();
        var scopeFactory = provider.GetRequiredService<IServiceScopeFactory>();

        var lookup = new RepositoryPaymentLookup(scopeFactory);
        var sink = new PaymentBillerOutcomeSink(
            scopeFactory,
            NullLogger<PaymentBillerOutcomeSink>.Instance);

        return (provider, repo, wallet, publisher, lookup, sink);
    }

    [Fact]
    public async Task RepositoryPaymentLookup_ValidatesExistenceAndGuidFormat()
    {
        var (provider, repo, _, _, lookup, _) = BuildHarness();
        await using var _ = provider;

        var payment = CreateUnknownTopUpNetPayment();
        await repo.AddAsync(payment);

        Assert.False(await lookup.ExistsAsync("not-a-guid"));
        Assert.False(await lookup.ExistsAsync(Guid.NewGuid().ToString()));
        Assert.True(await lookup.ExistsAsync(payment.Id.ToString()));
    }

    [Fact]
    public async Task TopUpNetSuccessCallback_SettlesWithPersistedFee_CompletesPayment_AndPublishesNotification()
    {
        var (provider, repo, wallet, publisher, lookup, sink) = BuildHarness();
        await using var _ = provider;

        var payment = CreateUnknownTopUpNetPayment(feeAmount: 4.25m);
        await repo.AddAsync(payment);

        var handler = new TopUpNetCallbackHandler(
            lookup,
            new InMemoryBillerCallbackLog(),
            sink,
            NullLogger<TopUpNetCallbackHandler>.Instance);

        var outcome = await handler.HandleAsync(
            new TopUpNetCallback(payment.Id.ToString(), "success", "TN-TXN-88"));

        Assert.Equal(CallbackOutcome.Processed, outcome);

        var updated = await repo.GetByIdAsync(payment.Id);
        Assert.NotNull(updated);
        Assert.Equal(PaymentStatus.Completed, updated!.Status);
        Assert.Equal("TN-TXN-88", updated.BillerReference);
        Assert.Equal(4.25m, wallet.LastSettledFee);
        Assert.Single(publisher.Events);
        Assert.Equal(PaymentOutcome.Completed, publisher.Events[0].Outcome);
        Assert.Equal("topup@example.com", publisher.Events[0].CustomerContact);
    }

    [Fact]
    public async Task TopUpNetFailedCallback_ReleasesFunds_RefundsPayment_AndPublishesFailureNotification()
    {
        var (provider, repo, wallet, publisher, lookup, sink) = BuildHarness();
        await using var _ = provider;

        var payment = CreateUnknownTopUpNetPayment();
        await repo.AddAsync(payment);

        var handler = new TopUpNetCallbackHandler(
            lookup,
            new InMemoryBillerCallbackLog(),
            sink,
            NullLogger<TopUpNetCallbackHandler>.Instance);

        var outcome = await handler.HandleAsync(
            new TopUpNetCallback(payment.Id.ToString(), "failed", "TN-FAIL-1"));

        Assert.Equal(CallbackOutcome.Processed, outcome);

        var updated = await repo.GetByIdAsync(payment.Id);
        Assert.NotNull(updated);
        Assert.Equal(PaymentStatus.Refunded, updated!.Status);
        Assert.Equal("TN-FAIL-1", updated.BillerReference);
        Assert.Equal("TopUpNet reported the top-up failed.", updated.FailureReason);
        Assert.Equal("TopUpNet reported the top-up failed.", wallet.LastReleaseReason);
        Assert.Single(publisher.Events);
        Assert.Equal(PaymentOutcome.Failed, publisher.Events[0].Outcome);
    }

    [Fact]
    public async Task TopUpNetCallback_UnknownPaymentId_ReturnsUnknownReferenceWithoutTouchingWallet()
    {
        var (provider, _, wallet, publisher, lookup, sink) = BuildHarness();
        await using var _ = provider;

        var handler = new TopUpNetCallbackHandler(
            lookup,
            new InMemoryBillerCallbackLog(),
            sink,
            NullLogger<TopUpNetCallbackHandler>.Instance);

        var outcome = await handler.HandleAsync(
            new TopUpNetCallback(Guid.NewGuid().ToString(), "success", "TN-1"));

        Assert.Equal(CallbackOutcome.UnknownReference, outcome);
        Assert.Null(wallet.LastSettledFee);
        Assert.Null(wallet.LastReleaseReason);
        Assert.Empty(publisher.Events);
    }

    [Fact]
    public async Task ConfirmedOutcome_WhenSettlementFails_KeepsPaymentUnknown()
    {
        var (provider, repo, wallet, publisher, _, sink) = BuildHarness();
        await using var _ = provider;

        wallet.SettleResult = new WalletOperationResult(false, "SETTLE_ERR", "Wallet down");
        var payment = CreateUnknownTopUpNetPayment();
        await repo.AddAsync(payment);

        await sink.OnFinalResultAsync(
            payment.Id.ToString(),
            new BillerResult(BillerResultStatus.Confirmed, BillerReference: "TN-99"));

        var updated = await repo.GetByIdAsync(payment.Id);
        Assert.Equal(PaymentStatus.Unknown, updated!.Status);
        Assert.Equal("TN-99", updated.BillerReference);
        Assert.Empty(publisher.Events);
    }

    [Fact]
    public async Task RefusedOutcome_WhenReleaseFails_RemainsFailedAndPublishesNotification()
    {
        var (provider, repo, wallet, publisher, _, sink) = BuildHarness();
        await using var _ = provider;

        wallet.ReleaseResult = new WalletOperationResult(false, "REL_ERR", "Release failed");
        var payment = CreateUnknownTopUpNetPayment();
        await repo.AddAsync(payment);

        await sink.OnFinalResultAsync(
            payment.Id.ToString(),
            new BillerResult(BillerResultStatus.Refused, Reason: "Subscriber invalid"));

        var updated = await repo.GetByIdAsync(payment.Id);
        Assert.Equal(PaymentStatus.Failed, updated!.Status);
        Assert.Single(publisher.Events);
        Assert.Equal(PaymentOutcome.Failed, publisher.Events[0].Outcome);
    }

    [Fact]
    public async Task AlreadyCompletedPayment_IgnoresRepeatedFinalResult()
    {
        var (provider, repo, wallet, publisher, _, sink) = BuildHarness();
        await using var _ = provider;

        var payment = CreateUnknownTopUpNetPayment();
        payment.TransitionTo(PaymentStatus.Completed);
        await repo.AddAsync(payment);

        await sink.OnFinalResultAsync(
            payment.Id.ToString(),
            new BillerResult(BillerResultStatus.Confirmed, BillerReference: "TN-DUP"));

        Assert.Null(wallet.LastSettledFee);
        Assert.Empty(publisher.Events);
    }

    [Fact]
    public async Task InvalidReferenceAndNonFinalStatus_AreSafelyIgnored()
    {
        var (provider, repo, wallet, publisher, _, sink) = BuildHarness();
        await using var _ = provider;

        await sink.OnFinalResultAsync("invalid-guid", new BillerResult(BillerResultStatus.Confirmed));
        await sink.OnFinalResultAsync(Guid.NewGuid().ToString(), new BillerResult(BillerResultStatus.Confirmed));

        var payment = CreateUnknownTopUpNetPayment();
        await repo.AddAsync(payment);
        await sink.OnFinalResultAsync(payment.Id.ToString(), new BillerResult(BillerResultStatus.Accepted));
        await sink.OnFinalResultAsync(payment.Id.ToString(), new BillerResult(BillerResultStatus.Timeout));

        Assert.Null(wallet.LastSettledFee);
        Assert.Null(wallet.LastReleaseReason);
        Assert.Empty(publisher.Events);
    }

    [Fact]
    public async Task WalletExceptionsAndNotificationException_AreHandledSafely()
    {
        var (provider, repo, wallet, publisher, _, sink) = BuildHarness();
        await using var _ = provider;

        var p1 = CreateUnknownTopUpNetPayment();
        await repo.AddAsync(p1);
        wallet.ThrowOnSettle = true;

        await sink.OnFinalResultAsync(
            p1.Id.ToString(),
            new BillerResult(BillerResultStatus.Confirmed, BillerReference: "TN-EX1"));

        Assert.Equal(PaymentStatus.Unknown, (await repo.GetByIdAsync(p1.Id))!.Status);

        wallet.ThrowOnSettle = false;
        wallet.ThrowOnRelease = true;
        publisher.ThrowOnPublish = true;

        var p2 = CreateUnknownTopUpNetPayment();
        await repo.AddAsync(p2);

        await sink.OnFinalResultAsync(
            p2.Id.ToString(),
            new BillerResult(BillerResultStatus.Refused, ErrorCode: "ERR-1"));

        Assert.Equal(PaymentStatus.Failed, (await repo.GetByIdAsync(p2.Id))!.Status);

        wallet.ThrowOnRelease = false;
        var p3 = CreateUnknownTopUpNetPayment();
        await repo.AddAsync(p3);

        await sink.OnFinalResultAsync(
            p3.Id.ToString(),
            new BillerResult(BillerResultStatus.Confirmed, BillerReference: "TN-EX2"));

        Assert.Equal(PaymentStatus.Completed, (await repo.GetByIdAsync(p3.Id))!.Status);
    }

    private sealed class StubWallet : IWalletPaymentGateway
    {
        public WalletOperationResult SettleResult { get; set; } = new(true);
        public WalletOperationResult ReleaseResult { get; set; } = new(true);
        public bool ThrowOnSettle { get; set; }
        public bool ThrowOnRelease { get; set; }
        public decimal? LastSettledFee { get; private set; }
        public string? LastReleaseReason { get; private set; }

        public Task<WalletOperationResult> HoldFundsAsync(
            Guid customerId, Guid paymentId, decimal amount, string currency,
            CancellationToken cancellationToken = default)
            => Task.FromResult(new WalletOperationResult(true));

        public Task<WalletOperationResult> ReleaseFundsAsync(
            Guid paymentId, string reason, CancellationToken cancellationToken = default)
        {
            LastReleaseReason = reason;
            if (ThrowOnRelease)
                throw new InvalidOperationException("Release threw");
            return Task.FromResult(ReleaseResult);
        }

        public Task<WalletOperationResult> SettleFundsAsync(
            Guid paymentId, decimal feeAmount, CancellationToken cancellationToken = default)
        {
            LastSettledFee = feeAmount;
            if (ThrowOnSettle)
                throw new InvalidOperationException("Settle threw");
            return Task.FromResult(SettleResult);
        }
    }

    private sealed class StubPublisher : IPaymentEventPublisher
    {
        public bool ThrowOnPublish { get; set; }
        public List<PaymentFinished> Events { get; } = [];

        public Task PublishAsync(PaymentFinished payment, CancellationToken ct = default)
        {
            if (ThrowOnPublish)
                throw new InvalidOperationException("Publish threw");
            Events.Add(payment);
            return Task.CompletedTask;
        }
    }
}
