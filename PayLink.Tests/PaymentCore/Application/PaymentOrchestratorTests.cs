
using PayLink.API.Billers;
using PayLink.API.Notifications;
using PayLink.API.PaymentCore.Application;
using PayLink.API.PaymentCore.Application.Abstractions;
using PayLink.API.PaymentCore.Application.Contracts;
using PayLink.API.PaymentCore.Application.Idempotency;
using PayLink.API.PaymentCore.Domain;
using PayLink.Tests.Billers;
using Xunit;
using BillerPaymentRequest = PayLink.API.PaymentCore.Application.Abstractions.BillerPaymentRequest;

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
    public async Task BillerRefused_ReleaseFailed_ShouldBecomeUnknown()
    {
        var wallet = new FakeWallet
        {
            ReleaseResult = new WalletOperationResult(
                false, "RELEASE_FAILED", "Release failed.")
        };

        var biller = new FakeBiller
        {
            Result = new BillerPaymentResult(BillerPaymentStatus.Refused)
        };

        var orchestrator = CreateOrchestrator(wallet, biller);

        var result = await orchestrator.CreatePaymentAsync(
            ValidRequest(), "release-failed-key");

        Assert.False(result.Succeeded);
        Assert.Equal(PaymentStatus.Unknown, result.Payment!.Status);
        Assert.True(wallet.ReleaseCalled);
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
    public async Task WalletHoldThrows_ShouldBecomeUnknown()
    {
        var wallet = new FakeWallet { ThrowOnHold = true };

        var orchestrator = CreateOrchestrator(
            wallet, new FakeBiller());

        var result = await orchestrator.CreatePaymentAsync(
            ValidRequest(), "hold-exception-key");

        Assert.False(result.Succeeded);
        Assert.Equal(PaymentStatus.Unknown, result.Payment!.Status);
        Assert.False(wallet.ReleaseCalled);
        Assert.False(wallet.SettleCalled);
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

    // 15. Hard Case 3: AquaCo refusal releases funds, marks Refunded, and publishes failure notification.
    [Fact]
    public async Task AquaCoRefusal_ShouldReleaseFunds_BecomeRefunded_AndPublishNotification()
    {
        var wallet = new FakeWallet();
        var eventPublisher = new FakePaymentEventPublisher();
        var aquaHandler = StubHandler.Returning(
            StubHandler.Xml("<PayResponse><Result>ERR</Result><Code>AQ-101</Code></PayResponse>"));

        var aquaAdapter = new AquaCoAdapter(
            new HttpClient(aquaHandler) { BaseAddress = new Uri("http://aquaco.test/") },
            TimeSpan.FromSeconds(5));
        var gateway = new BillerGateway(new BillerAdapterFactory([aquaAdapter]));

        var orchestrator = new PaymentOrchestrator(
            new FakeRepository(),
            new IdempotencyService(new FakeIdempotencyStore()),
            new FakeFraudChecker(),
            new FakeFeeCalculator(),
            wallet,
            gateway,
            eventPublisher);

        var request = new CreatePaymentRequest(
            Guid.NewGuid(),
            "AQUACO",
            250m,
            "EGP",
            new Dictionary<string, string> { ["meterNumber"] = "AQ-SUB-1" })
        {
            BillerId = Guid.NewGuid(),
            ServiceId = Guid.NewGuid(),
            CustomerContact = "customer@example.com"
        };

        var result = await orchestrator.CreatePaymentAsync(
            request, "aquaco-refusal-key");

        Assert.False(result.Succeeded);
        Assert.Equal(PaymentStatus.Refunded, result.Payment!.Status);
        Assert.True(wallet.ReleaseCalled);
        Assert.Equal(
            "The payment amount is higher than the water bill amount.",
            wallet.LastReleaseReason);
        Assert.True(eventPublisher.PublishCalled);
        Assert.NotNull(eventPublisher.LastPublished);
        Assert.Equal(PaymentOutcome.Failed, eventPublisher.LastPublished!.Outcome);
        Assert.Equal(
            "The payment amount is higher than the water bill amount.",
            eventPublisher.LastPublished.Reason);
    }

    // 16. Missing BillerId or ServiceId returns INVALID_BILLER_SERVICE without holding funds.
    [Fact]
    public async Task MissingBillerOrServiceId_ShouldReturnInvalidBillerService()
    {
        var wallet = new FakeWallet();
        var orchestrator = CreateOrchestrator(wallet, new FakeBiller());
        var request = ValidRequest() with { BillerId = Guid.Empty };

        var result = await orchestrator.CreatePaymentAsync(
            request, "missing-biller-id-key");

        Assert.False(result.Succeeded);
        Assert.Equal("INVALID_BILLER_SERVICE", result.Error!.Code);
        Assert.False(wallet.HoldCalled);
    }

    private static PaymentOrchestrator CreateOrchestrator(
        FakeWallet wallet,
        FakeBiller biller)
    {
        return new PaymentOrchestrator(
            new FakeRepository(),
            new IdempotencyService(new FakeIdempotencyStore()),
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
            BillerId = Guid.NewGuid(),
            ServiceId = Guid.NewGuid(),
            CustomerContact = "test@example.com"
        };
    }

    // Fake Payment Event Publisher
    private sealed class FakePaymentEventPublisher : IPaymentEventPublisher
    {
        public bool PublishCalled { get; private set; }
        public PaymentFinished? LastPublished { get; private set; }

        public Task PublishAsync(
            PaymentFinished payment,
            CancellationToken ct = default)
        {
            PublishCalled = true;
            LastPublished = payment;
            return Task.CompletedTask;
        }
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
    }

    // Fake Fraud Checker
    private sealed class FakeFraudChecker : IPaymentFraudChecker
    {
        public Task<FraudCheckResult> EvaluateAsync(
            Guid customerId,
            Guid serviceId,
            Guid? agentId,
            string paymentReference,
            decimal amount,
            CancellationToken cancellationToken = default)
            => Task.FromResult(new FraudCheckResult(true));
    }

    private sealed class RejectingFraudChecker : IPaymentFraudChecker
    {
        public Task<FraudCheckResult> EvaluateAsync(
            Guid customerId,
            Guid serviceId,
            Guid? agentId,
            string paymentReference,
            decimal amount,
            CancellationToken cancellationToken = default)
            => Task.FromResult(
                new FraudCheckResult(false, "Fraud detected"));
    }

    // Fake Fee Calculator
    private sealed class FakeFeeCalculator : IPaymentFeeCalculator
    {
        public Task<FeeCalculationResult> CalculateAsync(
            Guid billerId,
            Guid serviceId,
            decimal amount,
            CancellationToken cancellationToken = default)
            => Task.FromResult(new FeeCalculationResult(5m, amount + 5m));
    }

    private sealed class InvalidFeeCalculator : IPaymentFeeCalculator
    {
        public Task<FeeCalculationResult> CalculateAsync(
            Guid billerId,
            Guid serviceId,
            decimal amount,
            CancellationToken cancellationToken = default)
            => Task.FromResult(new FeeCalculationResult(-5m, amount - 5m));
    }

    // Fake Wallet
    private sealed class FakeWallet : IWalletPaymentGateway
    {
        public bool HoldCalled { get; private set; }
        public bool ReleaseCalled { get; private set; }
        public bool SettleCalled { get; private set; }
        public string? LastReleaseReason { get; private set; }
        public decimal? LastSettledFeeAmount { get; private set; }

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

            if (ThrowOnHold)
                throw new InvalidOperationException("Hold failed.");

            return Task.FromResult(HoldResult);
        }

        public Task<WalletOperationResult> ReleaseFundsAsync(
            Guid paymentId,
            string reason,
            CancellationToken cancellationToken = default)
        {
            ReleaseCalled = true;
            LastReleaseReason = reason;

            if (ThrowOnRelease)
                throw new InvalidOperationException("Release failed.");

            return Task.FromResult(ReleaseResult);
        }

        public Task<WalletOperationResult> SettleFundsAsync(
            Guid paymentId,
            decimal feeAmount,
            CancellationToken cancellationToken = default)
        {
            SettleCalled = true;
            LastSettledFeeAmount = feeAmount;

            if (ThrowOnSettle)
                throw new InvalidOperationException("Settlement failed.");

            return Task.FromResult(SettleResult);
        }
    }

    // Fake Biller
    private sealed class FakeBiller : IBillerGateway
    {
        public BillerPaymentResult Result { get; set; } = default!;
        public bool ThrowOnCall { get; set; }
        public int CallCount { get; private set; }

        public Task<BillerPaymentResult> PayAsync(
            BillerPaymentRequest request,
            CancellationToken cancellationToken = default)
        {
            CallCount++;

            if (ThrowOnCall)
                throw new InvalidOperationException("Biller unavailable.");

            return Task.FromResult(Result);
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
