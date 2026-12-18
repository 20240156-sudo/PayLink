using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using PayLink.API.Notifications;
using PayLink.API.PaymentCore.Application;
using PayLink.API.PaymentCore.Application.Abstractions;
using PayLink.API.PaymentCore.Application.Contracts;
using PayLink.API.PaymentCore.Application.Idempotency;
using PayLink.API.PaymentCore.Domain;
using PayLink.API.PaymentCore.Infrastructure;
using PayLink.API.PaymentCore.Presentation;
using Xunit;

namespace PayLink.Tests.PaymentCore.Presentation;

public class PaymentsControllerTests
{
    private const string AdminKey = "test-admin-secret";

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
    public async Task CreatePayment_Completed_ReturnsOk()
    {
        var controller = CreateController(
            new StubBiller(new BillerPaymentResult(BillerPaymentStatus.Completed, "B-1")),
            new StubWallet());

        var result = await controller.CreatePayment(ValidRequest(), "http-ok-1", CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var payload = Assert.IsType<PaymentOrchestrationResult>(ok.Value);
        Assert.True(payload.Succeeded);
        Assert.Equal(PaymentStatus.Completed, payload.Payment!.Status);
    }

    [Fact]
    public async Task CreatePayment_UnknownOrWalletHoldUnknown_ReturnsAccepted()
    {
        var unknownController = CreateController(
            new StubBiller(new BillerPaymentResult(BillerPaymentStatus.Timeout)),
            new StubWallet());

        var unknownResult = await unknownController.CreatePayment(ValidRequest(), "http-202-1", CancellationToken.None);
        Assert.IsType<AcceptedResult>(unknownResult);

        var holdUnknownController = CreateController(
            new StubBiller(new BillerPaymentResult(BillerPaymentStatus.Completed)),
            new StubWallet { ThrowOnHold = true });

        var holdUnknownResult = await holdUnknownController.CreatePayment(ValidRequest(), "http-202-2", CancellationToken.None);
        var accepted = Assert.IsType<AcceptedResult>(holdUnknownResult);
        var payload = Assert.IsType<PaymentOrchestrationResult>(accepted.Value);
        Assert.Equal("WALLET_HOLD_UNKNOWN", payload.Error!.Code);
        Assert.Equal(PaymentStatus.Initiated, payload.Payment!.Status);
    }

    [Fact]
    public async Task CreatePayment_RefusedAndReleaseFailed_ReturnsUnprocessableEntity()
    {
        var controller = CreateController(
            new StubBiller(new BillerPaymentResult(BillerPaymentStatus.Refused, RefusalReason: "Bad account")),
            new StubWallet { ReleaseResult = new WalletOperationResult(false, "RELEASE_FAILED", "Down") });

        var result = await controller.CreatePayment(ValidRequest(), "http-422-1", CancellationToken.None);

        var unproc = Assert.IsType<UnprocessableEntityObjectResult>(result);
        var payload = Assert.IsType<PaymentOrchestrationResult>(unproc.Value);
        Assert.Equal(PaymentStatus.Failed, payload.Payment!.Status);
        Assert.Equal("RELEASE_UNKNOWN", payload.Error!.Code);
    }

    [Fact]
    public async Task CreatePayment_IdempotencyConflict_ReturnsConflict()
    {
        var controller = CreateController(
            new StubBiller(new BillerPaymentResult(BillerPaymentStatus.Completed)),
            new StubWallet());

        var first = ValidRequest();
        await controller.CreatePayment(first, "http-409-1", CancellationToken.None);

        var second = first with { Amount = 999m };
        var result = await controller.CreatePayment(second, "http-409-1", CancellationToken.None);

        Assert.IsType<ConflictObjectResult>(result);
    }

    [Fact]
    public async Task GetPayment_WhenPaymentDoesNotExist_ReturnsNotFound()
    {
        var repository = new InMemoryPaymentRepository();
        var controller = new PaymentsController(null!, repository);

        var result = await controller.GetPayment(
            Guid.NewGuid(),
            CancellationToken.None);

        var notFound = Assert.IsType<NotFoundObjectResult>(result);
        var error = Assert.IsType<PaymentError>(notFound.Value);

        Assert.Equal("PAYMENT_NOT_FOUND", error.Code);
    }

    [Fact]
    public async Task GetPayment_WhenPaymentExists_ReturnsOk()
    {
        var repository = new InMemoryPaymentRepository();
        var payment = new Payment(150m, "EGP");
        await repository.AddAsync(payment);

        var controller = new PaymentsController(null!, repository);

        var result = await controller.GetPayment(payment.Id, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var dto = Assert.IsType<CreatePaymentResponse>(ok.Value);
        Assert.Equal(payment.Id, dto.PaymentId);
        Assert.Equal(150m, dto.Amount);
    }

    [Fact]
    public async Task SearchPaymentByReference_WithoutAdminKey_ReturnsUnauthorized()
    {
        var controller = CreateSupportController(new InMemoryPaymentRepository(), AdminKey, providedKey: null);

        var result = await controller.SearchPaymentByReference("any-ref", CancellationToken.None);

        var obj = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status401Unauthorized, obj.StatusCode);
    }

    [Fact]
    public async Task SearchPaymentByReference_WithWrongAdminKey_ReturnsForbidden()
    {
        var controller = CreateSupportController(new InMemoryPaymentRepository(), AdminKey, providedKey: "wrong-key");

        var result = await controller.SearchPaymentByReference("any-ref", CancellationToken.None);

        var obj = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status403Forbidden, obj.StatusCode);
    }

    [Fact]
    public async Task SearchPaymentByReference_WhenAdminKeyNotConfigured_ReturnsForbidden()
    {
        var controller = CreateSupportController(new InMemoryPaymentRepository(), configuredKey: null, providedKey: AdminKey);

        var result = await controller.SearchPaymentByReference("any-ref", CancellationToken.None);

        var obj = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status403Forbidden, obj.StatusCode);
    }

    [Fact]
    public async Task SearchPaymentByReference_WithBlankReference_ReturnsBadRequest()
    {
        var controller = CreateSupportController(new InMemoryPaymentRepository(), AdminKey, providedKey: AdminKey);

        var result = await controller.SearchPaymentByReference("   ", CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        var error = Assert.IsType<PaymentError>(badRequest.Value);
        Assert.Equal("MISSING_PAYMENT_REFERENCE", error.Code);
    }

    [Fact]
    public async Task SearchPaymentByReference_WhenNotFound_ReturnsNotFound()
    {
        var controller = CreateSupportController(new InMemoryPaymentRepository(), AdminKey, providedKey: AdminKey);

        var result = await controller.SearchPaymentByReference("DOES-NOT-EXIST", CancellationToken.None);

        var notFound = Assert.IsType<NotFoundObjectResult>(result);
        var error = Assert.IsType<PaymentError>(notFound.Value);
        Assert.Equal("PAYMENT_NOT_FOUND", error.Code);
    }

    [Fact]
    public async Task SearchPaymentByReference_WithValidPaymentReference_ReturnsFullChronologicalHistory()
    {
        var repository = new InMemoryPaymentRepository();
        var controller = CreateController(
            new StubBiller(new BillerPaymentResult(BillerPaymentStatus.Completed, "ELEC-REF-42")),
            new StubWallet(),
            repository,
            AdminKey,
            AdminKey);

        var created = await controller.CreatePayment(ValidRequest(), "fr20-key", CancellationToken.None);
        var okCreate = Assert.IsType<OkObjectResult>(created);
        var paymentId = Assert.IsType<PaymentOrchestrationResult>(okCreate.Value).Payment!.PaymentId;

        var byN = await controller.SearchPaymentByReference(paymentId.ToString("N"), CancellationToken.None);
        var okByN = Assert.IsType<OkObjectResult>(byN);
        var historyResponse = Assert.IsType<PaymentHistoryResponse>(okByN.Value);

        Assert.Equal(paymentId.ToString("N"), historyResponse.PaymentReference);
        Assert.Equal(paymentId, historyResponse.PaymentId);
        Assert.Equal("ELEC-REF-42", historyResponse.BillerReference);
        Assert.Equal(PaymentStatus.Completed, historyResponse.CurrentStatus);
        Assert.Equal(4, historyResponse.History.Count);
        Assert.Equal(PaymentStatus.Initiated, historyResponse.History[0].ToStatus);
        Assert.Equal(PaymentStatus.FundsHeld, historyResponse.History[1].ToStatus);
        Assert.Equal(PaymentStatus.SentToBiller, historyResponse.History[2].ToStatus);
        Assert.Equal(PaymentStatus.Completed, historyResponse.History[3].ToStatus);
        for (var i = 1; i < historyResponse.History.Count; i++)
        {
            Assert.True(historyResponse.History[i].ChangedAt >= historyResponse.History[i - 1].ChangedAt);
        }

        // BillerReference lookup must resolve to the same payment.
        var byBillerRef = await controller.SearchPaymentByReference("ELEC-REF-42", CancellationToken.None);
        var okByBillerRef = Assert.IsType<OkObjectResult>(byBillerRef);
        Assert.Equal(paymentId, Assert.IsType<PaymentHistoryResponse>(okByBillerRef.Value).PaymentId);
    }

    private static PaymentsController CreateSupportController(
        IPaymentRepository repository,
        string? configuredKey,
        string? providedKey)
    {
        var configData = new Dictionary<string, string?>();
        if (configuredKey is not null)
            configData["Admin:ApiKey"] = configuredKey;

        var config = new ConfigurationBuilder().AddInMemoryCollection(configData).Build();
        var controller = new PaymentsController(null!, repository, config)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        if (providedKey is not null)
            controller.Request.Headers["X-Admin-Key"] = providedKey;

        return controller;
    }

    private static PaymentsController CreateController(
        IBillerGateway biller,
        IWalletPaymentGateway wallet,
        IPaymentRepository? repository = null,
        string? configuredKey = AdminKey,
        string? providedKey = AdminKey)
    {
        repository ??= new InMemoryPaymentRepository();
        var orchestrator = new PaymentOrchestrator(
            repository,
            new IdempotencyService(new InMemoryIdempotencyStore()),
            new ApproveAllFraudChecker(),
            new FlatFeeCalculator(),
            wallet,
            biller,
            new NoOpPublisher());

        var configData = new Dictionary<string, string?>();
        if (configuredKey is not null)
            configData["Admin:ApiKey"] = configuredKey;

        var config = new ConfigurationBuilder().AddInMemoryCollection(configData).Build();
        var controller = new PaymentsController(orchestrator, repository, config)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        if (providedKey is not null)
            controller.Request.Headers["X-Admin-Key"] = providedKey;

        return controller;
    }

    private static CreatePaymentRequest ValidRequest() =>
        new(Guid.NewGuid(), "ELECTROCO", 100m, "EGP", new Dictionary<string, string> { ["meterNumber"] = "123" })
        {
            ServiceId = Guid.NewGuid(),
            CustomerContact = "secret-contact@example.com"
        };

    private sealed class ApproveAllFraudChecker : IPaymentFraudChecker
    {
        public Task<FraudCheckResult> EvaluateAsync(Guid customerId, decimal amount, CancellationToken cancellationToken = default)
            => Task.FromResult(new FraudCheckResult(true));
    }

    private sealed class FlatFeeCalculator : IPaymentFeeCalculator
    {
        public Task<FeeCalculationResult> CalculateAsync(string billerCode, decimal amount, CancellationToken cancellationToken = default)
            => Task.FromResult(new FeeCalculationResult(2.50m, amount + 2.50m));
    }

    private sealed class StubWallet : IWalletPaymentGateway
    {
        public bool ThrowOnHold { get; set; }
        public WalletOperationResult ReleaseResult { get; set; } = new(true);

        public Task<WalletOperationResult> HoldFundsAsync(Guid customerId, Guid paymentId, decimal amount, string currency, CancellationToken cancellationToken = default)
        {
            if (ThrowOnHold)
                throw new InvalidOperationException("Hold timeout");
            return Task.FromResult(new WalletOperationResult(true));
        }

        public Task<WalletOperationResult> ReleaseFundsAsync(Guid paymentId, CancellationToken cancellationToken = default)
            => Task.FromResult(ReleaseResult);

        public Task<WalletOperationResult> SettleFundsAsync(Guid paymentId, CancellationToken cancellationToken = default)
            => Task.FromResult(new WalletOperationResult(true));
    }

    private sealed class StubBiller(BillerPaymentResult result) : IBillerGateway
    {
        public Task<BillerPaymentResult> PayAsync(BillerPaymentRequest request, CancellationToken cancellationToken = default)
            => Task.FromResult(result);
    }

    private sealed class NoOpPublisher : IPaymentEventPublisher
    {
        public Task PublishAsync(PaymentFinished payment, CancellationToken ct = default)
            => Task.CompletedTask;
    }
}
