using PayLink.API.Notifications;
using PayLink.API.PaymentCore.Application;
using PayLink.API.PaymentCore.Application.Contracts;
using PayLink.API.PaymentCore.Application.Idempotency;
using Microsoft.AspNetCore.Mvc;
using PayLink.API.PaymentCore.Application.Abstractions;
using PayLink.API.PaymentCore.Domain;
using PayLink.API.PaymentCore.Infrastructure;
using PayLink.API.PaymentCore.Presentation;
using Xunit;
using BillerPaymentRequest = PayLink.API.PaymentCore.Application.Abstractions.BillerPaymentRequest;

namespace PayLink.Tests.PaymentCore.Presentation;

public class PaymentsControllerTests
{
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task CreatePayment_WithoutValidIdempotencyKey_ReturnsBadRequest(
        string key)
    {
        var controller = new PaymentsController(null!, null!);

        var result = await controller.CreatePayment(
            null!,
            key,
            CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);

        Assert.NotNull(badRequest.Value);
    }

    [Fact]
    public async Task CreatePayment_WhenCompleted_Returns200Ok()
    {
        var controller = CreateController(
            new BillerPaymentResult(BillerPaymentStatus.Completed, "B-1"));

        var result = await controller.CreatePayment(
            ValidRequest(),
            "ctrl-ok-key",
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var body = Assert.IsType<PaymentOrchestrationResult>(ok.Value);
        Assert.True(body.Succeeded);
        Assert.Equal(PaymentStatus.Completed, body.Payment!.Status);
    }

    [Fact]
    public async Task CreatePayment_WhenUnknown_Returns202Accepted()
    {
        var controller = CreateController(
            new BillerPaymentResult(BillerPaymentStatus.Pending));

        var result = await controller.CreatePayment(
            ValidRequest(),
            "ctrl-pending-key",
            CancellationToken.None);

        var accepted = Assert.IsType<AcceptedResult>(result);
        var body = Assert.IsType<PaymentOrchestrationResult>(accepted.Value);
        Assert.Equal(PaymentStatus.Unknown, body.Payment!.Status);
    }

    [Fact]
    public async Task CreatePayment_WhenRefused_Returns422UnprocessableEntity()
    {
        var controller = CreateController(
            new BillerPaymentResult(BillerPaymentStatus.Refused, RefusalReason: "Refused"));

        var result = await controller.CreatePayment(
            ValidRequest(),
            "ctrl-refused-key",
            CancellationToken.None);

        var unprocessable = Assert.IsType<UnprocessableEntityObjectResult>(result);
        var body = Assert.IsType<PaymentOrchestrationResult>(unprocessable.Value);
        Assert.Equal(PaymentStatus.Refunded, body.Payment!.Status);
    }

    [Fact]
    public async Task CreatePayment_WhenIdempotencyConflict_Returns409Conflict()
    {
        var repo = new InMemoryPaymentRepository();
        var idempotency = new IdempotencyService(new InMemoryIdempotencyStore());
        var controller = CreateController(
            new BillerPaymentResult(BillerPaymentStatus.Completed),
            repo,
            idempotency);

        var first = ValidRequest();
        await controller.CreatePayment(first, "ctrl-conflict-key", CancellationToken.None);

        var second = first with { Amount = 500m };
        var result = await controller.CreatePayment(second, "ctrl-conflict-key", CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result);
        var body = Assert.IsType<PaymentOrchestrationResult>(conflict.Value);
        Assert.Equal("IDEMPOTENCY_CONFLICT", body.Error!.Code);
    }

    [Fact]
    public async Task CreatePayment_WhenValidationFails_Returns400BadRequest()
    {
        var controller = CreateController(
            new BillerPaymentResult(BillerPaymentStatus.Completed));

        var result = await controller.CreatePayment(
            ValidRequest() with { Amount = 0m },
            "ctrl-bad-key",
            CancellationToken.None);

        var bad = Assert.IsType<BadRequestObjectResult>(result);
        var body = Assert.IsType<PaymentOrchestrationResult>(bad.Value);
        Assert.Equal("INVALID_AMOUNT", body.Error!.Code);
    }

    [Fact]
    public async Task GetPayment_WhenPaymentDoesNotExist_ReturnsNotFound()
    {
        var repository = new FakeRepository();
        var controller = new PaymentsController(null!, repository);

        var result = await controller.GetPayment(
            Guid.NewGuid(),
            CancellationToken.None);

        var notFound = Assert.IsType<NotFoundObjectResult>(result);
        var error = Assert.IsType<PaymentError>(notFound.Value);

        Assert.Equal("PAYMENT_NOT_FOUND", error.Code);
    }

    [Fact]
    public async Task GetPayment_WhenPaymentExists_ReturnsOkWithDetails()
    {
        var repository = new InMemoryPaymentRepository();
        var payment = new Payment(125m, "EGP");
        await repository.AddAsync(payment);
        var controller = new PaymentsController(null!, repository);

        var result = await controller.GetPayment(
            payment.Id,
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var body = Assert.IsType<CreatePaymentResponse>(ok.Value);
        Assert.Equal(payment.Id, body.PaymentId);
        Assert.Equal(125m, body.Amount);
        Assert.Equal(PaymentStatus.Initiated, body.Status);
    }

    private static PaymentsController CreateController(
        BillerPaymentResult billerResult,
        IPaymentRepository? repo = null,
        IdempotencyService? idempotency = null)
    {
        var repository = repo ?? new InMemoryPaymentRepository();
        var orchestrator = new PaymentOrchestrator(
            repository,
            idempotency ?? new IdempotencyService(new InMemoryIdempotencyStore()),
            new StubFraudChecker(),
            new StubFeeCalculator(),
            new StubWallet(),
            new StubBiller(billerResult),
            new StubPublisher());

        return new PaymentsController(orchestrator, repository);
    }

    private static CreatePaymentRequest ValidRequest() =>
        new(
            Guid.NewGuid(),
            "ELECTROCO",
            100m,
            "EGP",
            new Dictionary<string, string> { ["meterNumber"] = "MTR-1" })
        {
            BillerId = Guid.NewGuid(),
            ServiceId = Guid.NewGuid(),
            CustomerContact = "ctrl@example.com"
        };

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

    private sealed class StubBiller(BillerPaymentResult result) : IBillerGateway
    {
        public Task<BillerPaymentResult> PayAsync(
            BillerPaymentRequest request, CancellationToken cancellationToken = default)
            => Task.FromResult(result);
    }

    private sealed class StubPublisher : IPaymentEventPublisher
    {
        public Task PublishAsync(PaymentFinished payment, CancellationToken ct = default)
            => Task.CompletedTask;
    }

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
}
