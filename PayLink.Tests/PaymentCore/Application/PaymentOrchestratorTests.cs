
using PayLink.API.PaymentCore.Application;
using PayLink.API.PaymentCore.Application.Abstractions;
using PayLink.API.PaymentCore.Application.Contracts;
using PayLink.API.PaymentCore.Application.Idempotency;
using PayLink.API.PaymentCore.Domain;
using PayLink.API.Notifications;
using Xunit;

namespace PayLink.Tests.PaymentCore.Application;

public class PaymentOrchestratorTests
{
    // 1. Biller refusal and successful refund.
    [Fact]
    public async Task RefusedPayment_ShouldReleaseFunds_AndBecomeRefunded()
    {
        var wallet = new FakeWallet();
        var biller = new FakeBiller
        {
            Result = new BillerPaymentResult(
                BillerPaymentStatus.Refused,
                RefusalReason: "Biller refused")
        };

        var orchestrator = CreateOrchestrator(wallet, biller);

        var result = await orchestrator.CreatePaymentAsync(
            ValidRequest(), "refusal-key");

        Assert.False(result.Succeeded);
        Assert.Equal(PaymentStatus.Refunded, result.Payment!.Status);
        Assert.True(wallet.ReleaseCalled);
    }

    // 2. Biller timeout.
    [Fact]
    public async Task BillerTimeout_ShouldKeepFundsHeld_AndBecomeUnknown()
    {
        var wallet = new FakeWallet();
        var biller = new FakeBiller
        {
            Result = new BillerPaymentResult(BillerPaymentStatus.Timeout)
        };

        var orchestrator = CreateOrchestrator(wallet, biller);

        var result = await orchestrator.CreatePaymentAsync(
            ValidRequest(), "timeout-key");

        Assert.False(result.Succeeded);
        Assert.Equal(PaymentStatus.Unknown, result.Payment!.Status);
        Assert.False(wallet.ReleaseCalled);
        Assert.False(wallet.SettleCalled);
    }

    // 3. Successful payment.
    [Fact]
    public async Task SuccessfulPayment_ShouldSettleFunds_AndBecomeCompleted()
    {
        var wallet = new FakeWallet();
        var biller = new FakeBiller
        {
            Result = new BillerPaymentResult(
                BillerPaymentStatus.Completed,
                BillerReference: "BILLER-123")
        };

        var orchestrator = CreateOrchestrator(wallet, biller);

        var result = await orchestrator.CreatePaymentAsync(
            ValidRequest(), "success-key");

        Assert.True(result.Succeeded);
        Assert.Equal(PaymentStatus.Completed, result.Payment!.Status);
        Assert.True(wallet.SettleCalled);
        Assert.False(wallet.ReleaseCalled);
    }

    // 4. Fraud rejection happens before Payment creation.
    [Fact]
    public async Task FraudRejectedPayment_ShouldNotCreatePaymentOrHoldFunds()
    {
        var wallet = new FakeWallet();
        var biller = new FakeBiller();

        var orchestrator = new PaymentOrchestrator(
            new FakeRepository(),
            new IdempotencyService(new FakeIdempotencyStore()),
            new RejectingFraudChecker(),
            new FakeFeeCalculator(),
            wallet,
            biller,
            new FakePaymentEventPublisher());

        var result = await orchestrator.CreatePaymentAsync(
            ValidRequest(), "fraud-key");

        Assert.False(result.Succeeded);
        Assert.Null(result.Payment);
        Assert.Equal("FRAUD_REJECTED", result.Error!.Code);

        Assert.False(wallet.HoldCalled);
        Assert.False(wallet.ReleaseCalled);
        Assert.False(wallet.SettleCalled);
        Assert.Equal(0, biller.CallCount);
    }

    // 5. Same key and same request returns the original result.
    [Fact]
    public async Task SameIdempotencyKey_ShouldReturnOriginalPayment_WithoutDuplicateBillerCall()
    {
        var wallet = new FakeWallet();
        var biller = new FakeBiller
        {
            Result = new BillerPaymentResult(BillerPaymentStatus.Completed)
        };

        var store = new FakeIdempotencyStore();

        var orchestrator = new PaymentOrchestrator(
            new FakeRepository(),
            new IdempotencyService(store),
            new FakeFraudChecker(),
            new FakeFeeCalculator(),
            wallet,
            biller,
            new FakePaymentEventPublisher());

        var request = ValidRequest();

        var firstResult = await orchestrator.CreatePaymentAsync(
            request, "duplicate-test-key");

        var secondResult = await orchestrator.CreatePaymentAsync(
            request, "duplicate-test-key");

        Assert.True(firstResult.Succeeded);
        Assert.True(secondResult.Succeeded);
        Assert.True(secondResult.IsReplay);

        Assert.Equal(
            firstResult.Payment!.PaymentId,
            secondResult.Payment!.PaymentId);

        Assert.Equal(1, biller.CallCount);
    }

    // 6. Biller refuses but wallet release fails.
    [Fact]
    public async Task BillerRefused_ReleaseFailed_ShouldStayFailed_WithoutClaimingRefunded()
    {
        var wallet = new FakeWallet
        {
            ReleaseResult = new WalletOperationResult(
                false, "RELEASE_FAILED", "Release failed.")
        };

        var biller = new FakeBiller
        {
            Result = new BillerPaymentResult(BillerPaymentStatus.Refused, RefusalReason: "Account invalid")
        };

        var repository = new RecordingRepository();
        var orchestrator = CreateOrchestrator(wallet, biller, repository);

        var result = await orchestrator.CreatePaymentAsync(
            ValidRequest(), "release-failed-key");

        Assert.False(result.Succeeded);
        Assert.Equal(PaymentStatus.Failed, result.Payment!.Status);
        Assert.Equal("RELEASE_UNKNOWN", result.Error!.Code);
        Assert.True(wallet.ReleaseCalled);
        Assert.Equal(1, wallet.ReleaseCallCount);
        var history = await repository.GetHistoryAsync(result.Payment.PaymentId);
        Assert.Equal(
            new[] { PaymentStatus.Initiated, PaymentStatus.FundsHeld, PaymentStatus.SentToBiller, PaymentStatus.Failed },
            history.Select(h => h.ToStatus).ToArray());
    }

    // 7. Biller completes but wallet settlement fails.
    [Fact]
    public async Task BillerCompleted_SettlementFailed_ShouldBecomeUnknown()
    {
        var wallet = new FakeWallet
        {
            SettleResult = new WalletOperationResult(
                false, "SETTLEMENT_FAILED", "Settlement failed.")
        };

        var biller = new FakeBiller
        {
            Result = new BillerPaymentResult(BillerPaymentStatus.Completed)
        };

        var orchestrator = CreateOrchestrator(wallet, biller);

        var result = await orchestrator.CreatePaymentAsync(
            ValidRequest(), "settlement-failed-key");

        Assert.False(result.Succeeded);
        Assert.Equal(PaymentStatus.Unknown, result.Payment!.Status);
        Assert.True(wallet.SettleCalled);
        Assert.False(wallet.ReleaseCalled);
    }

    // 8. Wallet hold throws an exception.
    [Fact]
    public async Task WalletHoldThrows_ShouldStayInitiated_ForReconciliation()
    {
        var wallet = new FakeWallet { ThrowOnHold = true };
        var biller = new FakeBiller();

        var orchestrator = CreateOrchestrator(wallet, biller);

        var result = await orchestrator.CreatePaymentAsync(
            ValidRequest(), "hold-exception-key");

        Assert.False(result.Succeeded);
        Assert.Equal(PaymentStatus.Initiated, result.Payment!.Status);
        Assert.Equal("WALLET_HOLD_UNKNOWN", result.Error!.Code);
        Assert.False(wallet.ReleaseCalled);
        Assert.False(wallet.SettleCalled);
        Assert.Equal(0, biller.CallCount);
    }

    // 9. Biller throws an exception.
    [Fact]
    public async Task BillerThrows_ShouldBecomeUnknown_WithoutReleasingFunds()
    {
        var wallet = new FakeWallet();
        var biller = new FakeBiller { ThrowOnCall = true };

        var orchestrator = CreateOrchestrator(wallet, biller);

        var result = await orchestrator.CreatePaymentAsync(
            ValidRequest(), "biller-exception-key");

        Assert.False(result.Succeeded);
        Assert.Equal(PaymentStatus.Unknown, result.Payment!.Status);
        Assert.False(wallet.ReleaseCalled);
        Assert.False(wallet.SettleCalled);
    }

    // 10. Insufficient wallet funds.
    [Fact]
    public async Task InsufficientFunds_ShouldRejectPayment_WithoutCallingBiller()
    {
        var wallet = new FakeWallet
        {
            HoldResult = new WalletOperationResult(
                false, "INSUFFICIENT_FUNDS", "Insufficient balance.")
        };

        var biller = new FakeBiller();

        var orchestrator = CreateOrchestrator(wallet, biller);

        var result = await orchestrator.CreatePaymentAsync(
            ValidRequest(), "insufficient-funds-key");

        Assert.False(result.Succeeded);
        Assert.Equal(PaymentStatus.Rejected, result.Payment!.Status);
        Assert.True(wallet.HoldCalled);
        Assert.Equal(0, biller.CallCount);
    }

    // 11. Same key with a different request returns conflict.
    [Fact]
    public async Task SameIdempotencyKey_DifferentRequest_ShouldReturnConflict()
    {
        var wallet = new FakeWallet();
        var biller = new FakeBiller
        {
            Result = new BillerPaymentResult(BillerPaymentStatus.Completed)
        };

        var orchestrator = CreateOrchestrator(wallet, biller);

        var firstRequest = ValidRequest();
        var secondRequest = firstRequest with { Amount = 200m };

        await orchestrator.CreatePaymentAsync(firstRequest, "conflict-key");

        var result = await orchestrator.CreatePaymentAsync(
            secondRequest, "conflict-key");

        Assert.False(result.Succeeded);
        Assert.Equal("IDEMPOTENCY_CONFLICT", result.Error!.Code);
        Assert.Equal(1, biller.CallCount);
    }

    // 12. Invalid fee calculation.
    [Fact]
    public async Task InvalidFeeCalculation_ShouldNotHoldFunds()
    {
        var wallet = new FakeWallet();

        var orchestrator = new PaymentOrchestrator(
            new FakeRepository(),
            new IdempotencyService(new FakeIdempotencyStore()),
            new FakeFraudChecker(),
            new InvalidFeeCalculator(),
            wallet,
            new FakeBiller(),
            new FakePaymentEventPublisher());

        var result = await orchestrator.CreatePaymentAsync(
            ValidRequest(), "invalid-fee-key");

        Assert.False(result.Succeeded);
        Assert.Equal("INVALID_FEE_CALCULATION", result.Error!.Code);
        Assert.False(wallet.HoldCalled);
    }

    // 13. Biller payment request preserves all supplied values.
    [Fact]
    public void BillerPaymentRequest_ShouldPreserveAllProperties()
    {
        var paymentId = Guid.NewGuid();
        var serviceId = Guid.NewGuid();

        var parameters = new Dictionary<string, string>
        {
            ["SubscriberId"] = "SUB-123",
            ["AccountType"] = "Electricity"
        };

        var request = new BillerPaymentRequest(
            paymentId,
            serviceId,
            "ELECTROCO",
            350.75m,
            "EGP",
            parameters);

        Assert.Equal(paymentId, request.PaymentId);
        Assert.Equal(serviceId, request.ServiceId);
        Assert.Equal("ELECTROCO", request.BillerCode);
        Assert.Equal(350.75m, request.Amount);
        Assert.Equal("EGP", request.Currency);
        Assert.Same(parameters, request.Parameters);
        Assert.Equal("SUB-123", request.Parameters["SubscriberId"]);
        Assert.Equal("Electricity", request.Parameters["AccountType"]);
    }

    // 14. Biller payment request supports record equality.
    [Fact]
    public void BillerPaymentRequest_WithSameValues_ShouldBeEqual()
    {
        var paymentId = Guid.NewGuid();
        var serviceId = Guid.NewGuid();

        var parameters = new Dictionary<string, string>
        {
            ["SubscriberId"] = "SUB-123"
        };

        var first = new BillerPaymentRequest(
            paymentId, serviceId, "ELECTROCO", 350m, "EGP", parameters);

        var second = new BillerPaymentRequest(
            paymentId, serviceId, "ELECTROCO", 350m, "EGP", parameters);

        Assert.Equal(first, second);
    }

    [Fact]
    public async Task Orchestration_ShouldExecuteStepsInStrictOrder()
    {
        var steps = new List<string>();
        var repository = new RecordingRepository(steps);
        var fraud = new TrackingFraudChecker(steps);
        var fees = new TrackingFeeCalculator(steps);
        var wallet = new FakeWallet(steps);
        var biller = new FakeBiller(steps)
        {
            Result = new BillerPaymentResult(BillerPaymentStatus.Completed, "EXT-OK-1")
        };
        var publisher = new TrackingPublisher(steps);

        var orchestrator = new PaymentOrchestrator(
            repository,
            new IdempotencyService(new InMemoryIdempotencyStore()),
            fraud,
            fees,
            wallet,
            biller,
            publisher);

        var result = await orchestrator.CreatePaymentAsync(ValidRequest(), "order-key");

        Assert.True(result.Succeeded);
        Assert.Equal(PaymentStatus.Completed, result.Payment!.Status);
        Assert.Equal(
            new[]
            {
                "fraud",
                "fee",
                "repo:add:Initiated",
                "wallet:hold",
                "repo:update:FundsHeld",
                "repo:update:SentToBiller",
                "biller:pay",
                "wallet:settle",
                "repo:update:Completed",
                "event:Completed"
            },
            steps);
    }

    [Fact]
    public async Task HardCase3_BillerRefusal_ShouldReleaseOnce_PreserveReason_RecordHistory_AndReplaySafely()
    {
        var repository = new RecordingRepository();
        var fraud = new TrackingFraudChecker();
        var wallet = new FakeWallet();
        var biller = new FakeBiller
        {
            Result = new BillerPaymentResult(
                BillerPaymentStatus.Refused,
                BillerReference: "AQUA-REF-7",
                RefusalReason: "Meter number not found")
        };
        var publisher = new TrackingPublisher();

        var orchestrator = new PaymentOrchestrator(
            repository,
            new IdempotencyService(new InMemoryIdempotencyStore()),
            fraud,
            new FakeFeeCalculator(),
            wallet,
            biller,
            publisher);

        var request = ValidRequest();
        var first = await orchestrator.CreatePaymentAsync(request, "hc3-key");
        var replay = await orchestrator.CreatePaymentAsync(request, "hc3-key");

        Assert.False(first.Succeeded);
        Assert.Equal(PaymentStatus.Refunded, first.Payment!.Status);
        Assert.Equal("BILLER_REFUSED", first.Error!.Code);
        Assert.Equal("Meter number not found", first.Error.Message);
        Assert.True(replay.IsReplay);
        Assert.Equal(first.Payment.PaymentId, replay.Payment!.PaymentId);
        Assert.Equal(1, wallet.ReleaseCallCount);
        Assert.Equal(1, biller.CallCount);
        Assert.Contains(first.Payment.PaymentId.ToString("N"), fraud.ReleasedReferences);

        var history = await repository.GetHistoryAsync(first.Payment.PaymentId);
        Assert.Equal(
            new[] { PaymentStatus.Initiated, PaymentStatus.FundsHeld, PaymentStatus.SentToBiller, PaymentStatus.Failed, PaymentStatus.Refunded },
            history.Select(h => h.ToStatus).ToArray());
        Assert.Equal("Meter number not found", history[3].Reason);
        Assert.Single(publisher.Published);
        Assert.Equal(PaymentOutcome.Failed, publisher.Published[0].Outcome);
    }

    [Fact]
    public async Task HardCase8_NewBiller_WorksThroughIBillerGatewayWithoutOrchestratorChanges()
    {
        var wallet = new FakeWallet();
        var gasCoGateway = new FakeBiller
        {
            Result = new BillerPaymentResult(BillerPaymentStatus.Completed, "GASCO-2026-001")
        };
        var repository = new RecordingRepository();
        var orchestrator = CreateOrchestrator(wallet, gasCoGateway, repository);

        var request = new CreatePaymentRequest(
            Guid.NewGuid(),
            "GASCO",
            275.50m,
            "EGP",
            new Dictionary<string, string> { ["gasAccount"] = "GAS-9988" })
        {
            ServiceId = Guid.NewGuid(),
            CustomerContact = "customer@paylink.test"
        };

        var result = await orchestrator.CreatePaymentAsync(request, "hc8-gasco-key");

        Assert.True(result.Succeeded);
        Assert.Equal(PaymentStatus.Completed, result.Payment!.Status);
        Assert.Equal("GASCO", gasCoGateway.LastRequest!.BillerCode);
        Assert.Equal(275.50m, gasCoGateway.LastRequest.Amount);
        var saved = await repository.GetByIdAsync(result.Payment.PaymentId);
        Assert.Equal("GASCO-2026-001", saved!.BillerReference);
    }

    [Fact]
    public async Task ConcurrentRequests_WithSameIdempotencyKey_ShouldCreateOnlyOnePayment()
    {
        var wallet = new FakeWallet();
        var biller = new FakeBiller
        {
            Delay = TimeSpan.FromMilliseconds(50),
            Result = new BillerPaymentResult(BillerPaymentStatus.Completed, "CONC-1")
        };
        var orchestrator = CreateOrchestrator(wallet, biller, new RecordingRepository());
        var request = ValidRequest();

        var results = await Task.WhenAll(
            orchestrator.CreatePaymentAsync(request, "concurrent-key"),
            orchestrator.CreatePaymentAsync(request, "concurrent-key"),
            orchestrator.CreatePaymentAsync(request, "concurrent-key"));

        Assert.Equal(1, results.Count(r => r.Succeeded));
        Assert.Equal(2, results.Count(r => !r.Succeeded && r.Error?.Code == "PAYMENT_IN_PROGRESS"));
        Assert.Equal(1, biller.CallCount);
        Assert.Equal(1, wallet.HoldCallCount);
    }

    [Fact]
    public async Task FraudRejected_ShouldReleaseIdempotencyKey_ForRetry()
    {
        var wallet = new FakeWallet();
        var biller = new FakeBiller { Result = new BillerPaymentResult(BillerPaymentStatus.Completed) };
        var idempotencyStore = new InMemoryIdempotencyStore();
        var repo = new RecordingRepository();

        var rejecting = new PaymentOrchestrator(
            repo, new IdempotencyService(idempotencyStore), new RejectingFraudChecker(),
            new FakeFeeCalculator(), wallet, biller, new FakePaymentEventPublisher());

        var req = ValidRequest();
        var rejected = await rejecting.CreatePaymentAsync(req, "retry-after-fraud");
        Assert.False(rejected.Succeeded);
        Assert.Equal("FRAUD_REJECTED", rejected.Error!.Code);

        var allowing = new PaymentOrchestrator(
            repo, new IdempotencyService(idempotencyStore), new FakeFraudChecker(),
            new FakeFeeCalculator(), wallet, biller, new FakePaymentEventPublisher());

        var allowed = await allowing.CreatePaymentAsync(req, "retry-after-fraud");
        Assert.True(allowed.Succeeded);
    }

    [Fact]
    public async Task BillerPending_AndSettlementThrows_ShouldBecomeUnknown_WithoutRelease()
    {
        var pendingWallet = new FakeWallet();
        var pendingBiller = new FakeBiller { Result = new BillerPaymentResult(BillerPaymentStatus.Pending) };
        var pending = await CreateOrchestrator(pendingWallet, pendingBiller)
            .CreatePaymentAsync(ValidRequest(), "pending-key");

        Assert.False(pending.Succeeded);
        Assert.Equal(PaymentStatus.Unknown, pending.Payment!.Status);
        Assert.False(pendingWallet.ReleaseCalled);

        var settleThrowWallet = new FakeWallet { ThrowOnSettle = true };
        var completedBiller = new FakeBiller { Result = new BillerPaymentResult(BillerPaymentStatus.Completed) };
        var settleUnknown = await CreateOrchestrator(settleThrowWallet, completedBiller)
            .CreatePaymentAsync(ValidRequest(), "settle-throw-key");

        Assert.False(settleUnknown.Succeeded);
        Assert.Equal(PaymentStatus.Unknown, settleUnknown.Payment!.Status);
        Assert.Equal("SETTLEMENT_UNKNOWN", settleUnknown.Error!.Code);
        Assert.False(settleThrowWallet.ReleaseCalled);
    }

    [Fact]
    public async Task BillerRefused_ReleaseThrows_ShouldStayFailed_WithReleaseUnknown()
    {
        var wallet = new FakeWallet { ThrowOnRelease = true };
        var biller = new FakeBiller { Result = new BillerPaymentResult(BillerPaymentStatus.Refused) };

        var result = await CreateOrchestrator(wallet, biller)
            .CreatePaymentAsync(ValidRequest(), "release-throw-key");

        Assert.False(result.Succeeded);
        Assert.Equal(PaymentStatus.Failed, result.Payment!.Status);
        Assert.Equal("RELEASE_UNKNOWN", result.Error!.Code);
    }

    [Fact]
    public async Task InsufficientFunds_ShouldReleaseFraudReservation()
    {
        var fraud = new TrackingFraudChecker();
        var wallet = new FakeWallet
        {
            HoldResult = new WalletOperationResult(false, "INSUFFICIENT_FUNDS", "Low balance")
        };
        var orchestrator = new PaymentOrchestrator(
            new RecordingRepository(),
            new IdempotencyService(new InMemoryIdempotencyStore()),
            fraud,
            new FakeFeeCalculator(),
            wallet,
            new FakeBiller(),
            new FakePaymentEventPublisher());

        var result = await orchestrator.CreatePaymentAsync(ValidRequest(), "low-balance-key");

        Assert.False(result.Succeeded);
        Assert.Equal(PaymentStatus.Rejected, result.Payment!.Status);
        Assert.Contains(result.Payment.PaymentId.ToString("N"), fraud.ReleasedReferences);
    }

    [Fact]
    public async Task EventPublisherThrows_ShouldNotFailCompletedPayment()
    {
        var orchestrator = new PaymentOrchestrator(
            new RecordingRepository(),
            new IdempotencyService(new InMemoryIdempotencyStore()),
            new FakeFraudChecker(),
            new FakeFeeCalculator(),
            new FakeWallet(),
            new FakeBiller { Result = new BillerPaymentResult(BillerPaymentStatus.Completed) },
            new ThrowingPublisher());

        var result = await orchestrator.CreatePaymentAsync(ValidRequest(), "pub-throw-key");

        Assert.True(result.Succeeded);
        Assert.Equal(PaymentStatus.Completed, result.Payment!.Status);
    }

    [Fact]
    public async Task InvalidIdempotencyKey_ShouldReturnErrorWithoutCallingServices()
    {
        var wallet = new FakeWallet();
        var biller = new FakeBiller();

        var result = await CreateOrchestrator(wallet, biller)
            .CreatePaymentAsync(ValidRequest(), "   ");

        Assert.False(result.Succeeded);
        Assert.Equal("INVALID_IDEMPOTENCY_KEY", result.Error!.Code);
        Assert.False(wallet.HoldCalled);
        Assert.Equal(0, biller.CallCount);
    }

    private static PaymentOrchestrator CreateOrchestrator(
        FakeWallet wallet,
        FakeBiller biller,
        IPaymentRepository? repository = null)
    {
        return new PaymentOrchestrator(
            repository ?? new FakeRepository(),
            new IdempotencyService(new InMemoryIdempotencyStore()),
            new FakeFraudChecker(),
            new FakeFeeCalculator(),
            wallet,
            biller,
            new FakePaymentEventPublisher());
    }

    private static CreatePaymentRequest ValidRequest()
    {
        return new CreatePaymentRequest(
            Guid.NewGuid(),
            "TEST_BILLER",
            100m,
            "EGP",
            new Dictionary<string, string>())
        {
            ServiceId = Guid.NewGuid(),
            CustomerContact = "test@example.com"
        };
    }

    // Fake Payment Event Publisher
    private sealed class FakePaymentEventPublisher : IPaymentEventPublisher
    {
        public Task PublishAsync(
            PaymentFinished payment,
            CancellationToken ct = default)
            => Task.CompletedTask;
    }

    private sealed class TrackingPublisher(List<string>? steps = null) : IPaymentEventPublisher
    {
        public List<PaymentFinished> Published { get; } = [];

        public Task PublishAsync(PaymentFinished payment, CancellationToken ct = default)
        {
            steps?.Add($"event:{payment.Outcome}");
            Published.Add(payment);
            return Task.CompletedTask;
        }
    }

    private sealed class ThrowingPublisher : IPaymentEventPublisher
    {
        public Task PublishAsync(PaymentFinished payment, CancellationToken ct = default)
            => throw new InvalidOperationException("RabbitMQ down");
    }

    // Fake Repository
    private sealed class FakeRepository : IPaymentRepository
    {
        public Task AddAsync(
            Payment payment,
            CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task UpdateAsync(
            Payment payment,
            CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task<Payment?> GetByIdAsync(
            Guid paymentId,
            CancellationToken cancellationToken = default)
            => Task.FromResult<Payment?>(null);

        public Task<IReadOnlyList<PaymentHistoryEntry>> GetHistoryAsync(
            Guid paymentId,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<PaymentHistoryEntry>>(Array.Empty<PaymentHistoryEntry>());
    }

    private sealed class RecordingRepository(List<string>? steps = null) : IPaymentRepository
    {
        private readonly Dictionary<Guid, Payment> _payments = new();
        private readonly Dictionary<Guid, PaymentStatus> _lastStatuses = new();
        private readonly Dictionary<Guid, List<PaymentHistoryEntry>> _history = new();

        public Task AddAsync(Payment payment, CancellationToken cancellationToken = default)
        {
            steps?.Add($"repo:add:{payment.Status}");
            _payments[payment.Id] = payment;
            _lastStatuses[payment.Id] = payment.Status;
            _history[payment.Id] = [new PaymentHistoryEntry(payment.Id, null, payment.Status, DateTime.UtcNow, "SYSTEM", "Payment created.")];
            return Task.CompletedTask;
        }

        public Task UpdateAsync(Payment payment, CancellationToken cancellationToken = default)
            => UpdateAsync(payment, "SYSTEM", null, cancellationToken);

        public Task UpdateAsync(Payment payment, string? changedBy, string? reason, CancellationToken cancellationToken = default)
        {
            var prev = _lastStatuses[payment.Id];
            if (prev != payment.Status)
            {
                steps?.Add($"repo:update:{payment.Status}");
                _history[payment.Id].Add(new PaymentHistoryEntry(payment.Id, prev, payment.Status, DateTime.UtcNow, changedBy ?? "SYSTEM", reason));
                _lastStatuses[payment.Id] = payment.Status;
            }
            _payments[payment.Id] = payment;
            return Task.CompletedTask;
        }

        public Task<Payment?> GetByIdAsync(Guid paymentId, CancellationToken cancellationToken = default)
            => Task.FromResult(_payments.GetValueOrDefault(paymentId));

        public Task<Payment?> GetByReferenceAsync(string reference, CancellationToken cancellationToken = default)
        {
            if (Guid.TryParse(reference, out var id))
                return Task.FromResult(_payments.GetValueOrDefault(id));
            return Task.FromResult(_payments.Values.FirstOrDefault(p => p.BillerReference == reference));
        }

        public Task<IReadOnlyList<PaymentHistoryEntry>> GetHistoryAsync(Guid paymentId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<PaymentHistoryEntry>>(
                _history.TryGetValue(paymentId, out var list) ? list.ToList() : Array.Empty<PaymentHistoryEntry>());
    }

    private sealed class TrackingFraudChecker(List<string>? steps = null) : IPaymentFraudChecker
    {
        public List<string> ReleasedReferences { get; } = [];

        public Task<FraudCheckResult> EvaluateAsync(Guid customerId, decimal amount, CancellationToken cancellationToken = default)
        {
            steps?.Add("fraud");
            return Task.FromResult(new FraudCheckResult(true));
        }

        public Task ReleaseReservationAsync(string paymentReference, CancellationToken cancellationToken = default)
        {
            ReleasedReferences.Add(paymentReference);
            return Task.CompletedTask;
        }
    }

    private sealed class TrackingFeeCalculator(List<string> steps) : IPaymentFeeCalculator
    {
        public Task<FeeCalculationResult> CalculateAsync(string billerCode, decimal amount, CancellationToken cancellationToken = default)
        {
            steps.Add("fee");
            return Task.FromResult(new FeeCalculationResult(5m, amount + 5m));
        }
    }

    // Fake Fraud Checker
    private sealed class FakeFraudChecker : IPaymentFraudChecker
    {
        public Task<FraudCheckResult> EvaluateAsync(
            Guid customerId,
            decimal amount,
            CancellationToken cancellationToken = default)
            => Task.FromResult(new FraudCheckResult(true));
    }

    private sealed class RejectingFraudChecker : IPaymentFraudChecker
    {
        public Task<FraudCheckResult> EvaluateAsync(
            Guid customerId,
            decimal amount,
            CancellationToken cancellationToken = default)
            => Task.FromResult(
                new FraudCheckResult(false, "Fraud detected"));
    }

    // Fake Fee Calculator
    private sealed class FakeFeeCalculator : IPaymentFeeCalculator
    {
        public Task<FeeCalculationResult> CalculateAsync(
            string billerCode,
            decimal amount,
            CancellationToken cancellationToken = default)
            => Task.FromResult(new FeeCalculationResult(5m, amount + 5m));
    }

    private sealed class InvalidFeeCalculator : IPaymentFeeCalculator
    {
        public Task<FeeCalculationResult> CalculateAsync(
            string billerCode,
            decimal amount,
            CancellationToken cancellationToken = default)
            => Task.FromResult(new FeeCalculationResult(-5m, amount - 5m));
    }

    // Fake Wallet
    private sealed class FakeWallet(List<string>? steps = null) : IWalletPaymentGateway
    {
        public bool HoldCalled { get; private set; }
        public bool ReleaseCalled { get; private set; }
        public bool SettleCalled { get; private set; }
        public int HoldCallCount { get; private set; }
        public int ReleaseCallCount { get; private set; }
        public int SettleCallCount { get; private set; }

        public bool ThrowOnHold { get; set; }
        public bool ThrowOnRelease { get; set; }
        public bool ThrowOnSettle { get; set; }

        public WalletOperationResult HoldResult { get; set; } = new(true);
        public WalletOperationResult ReleaseResult { get; set; } = new(true);
        public WalletOperationResult SettleResult { get; set; } = new(true);

        public Task<WalletOperationResult> HoldFundsAsync(
            Guid customerId,
            Guid paymentId,
            decimal amount,
            string currency,
            CancellationToken cancellationToken = default)
        {
            HoldCalled = true;
            HoldCallCount++;
            steps?.Add("wallet:hold");

            if (ThrowOnHold)
                throw new InvalidOperationException("Hold failed.");

            return Task.FromResult(HoldResult);
        }

        public Task<WalletOperationResult> ReleaseFundsAsync(
            Guid paymentId,
            CancellationToken cancellationToken = default)
        {
            ReleaseCalled = true;
            ReleaseCallCount++;
            steps?.Add("wallet:release");

            if (ThrowOnRelease)
                throw new InvalidOperationException("Release failed.");

            return Task.FromResult(ReleaseResult);
        }

        public Task<WalletOperationResult> SettleFundsAsync(
            Guid paymentId,
            CancellationToken cancellationToken = default)
        {
            SettleCalled = true;
            SettleCallCount++;
            steps?.Add("wallet:settle");

            if (ThrowOnSettle)
                throw new InvalidOperationException("Settlement failed.");

            return Task.FromResult(SettleResult);
        }
    }

    // Fake Biller
    private sealed class FakeBiller(List<string>? steps = null) : IBillerGateway
    {
        public BillerPaymentResult Result { get; set; } = default!;
        public bool ThrowOnCall { get; set; }
        public int CallCount { get; private set; }
        public TimeSpan Delay { get; set; }
        public BillerPaymentRequest? LastRequest { get; private set; }

        public async Task<BillerPaymentResult> PayAsync(
            BillerPaymentRequest request,
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            LastRequest = request;
            steps?.Add("biller:pay");

            if (Delay > TimeSpan.Zero)
                await Task.Delay(Delay, cancellationToken);

            if (ThrowOnCall)
                throw new InvalidOperationException("Biller unavailable.");

            return Result;
        }
    }

    // Fake Idempotency Store
    private sealed class FakeIdempotencyStore : IIdempotencyStore
    {
        private readonly Dictionary<string, IdempotencyRecord> _records = new();

        public Task<IdempotencyClaimResult> TryAcquireAsync(
            string key,
            string requestHash,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (_records.TryGetValue(key, out var existing))
            {
                if (existing.RequestHash != requestHash)
                {
                    return Task.FromResult(
                        new IdempotencyClaimResult(
                            IdempotencyClaimStatus.Conflict));
                }

                return Task.FromResult(
                    new IdempotencyClaimResult(
                        existing.IsCompleted
                            ? IdempotencyClaimStatus.Existing
                            : IdempotencyClaimStatus.InProgress,
                        existing));
            }

            var record = new IdempotencyRecord
            {
                Key = key,
                RequestHash = requestHash,
                PaymentId = Guid.Empty,
                ResponseStatusCode = 0,
                ResponseBody = string.Empty,
                IsCompleted = false
            };

            _records[key] = record;

            return Task.FromResult(
                new IdempotencyClaimResult(
                    IdempotencyClaimStatus.Acquired,
                    record));
        }

        public Task CompleteAsync(
            string key,
            IdempotencyRecord record,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _records[key] = record;
            return Task.CompletedTask;
        }
    }
}
