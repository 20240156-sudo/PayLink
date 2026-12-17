using PayLink.API.PaymentCore.Application.Contracts;
using Microsoft.AspNetCore.Mvc;
using PayLink.API.PaymentCore.Application.Abstractions;
using PayLink.API.PaymentCore.Domain;
using PayLink.API.PaymentCore.Presentation;
using Xunit;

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
