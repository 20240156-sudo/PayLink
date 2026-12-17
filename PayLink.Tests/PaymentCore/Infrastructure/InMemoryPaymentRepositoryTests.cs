
using PayLink.API.PaymentCore.Domain;
using PayLink.API.PaymentCore.Infrastructure;

namespace PayLink.Tests.PaymentCore.Infrastructure;

public class InMemoryPaymentRepositoryTests
{
    [Fact]
    public async Task AddAsync_ValidPayment_AddsPayment()
    {
        var repository = new InMemoryPaymentRepository();
        var payment = new Payment(100m, "EGP");

        await repository.AddAsync(payment);

        var result = await repository.GetByIdAsync(payment.Id);

        Assert.NotNull(result);
        Assert.Equal(payment.Id, result.Id);
    }

    [Fact]
    public async Task AddAsync_DuplicatePayment_ThrowsInvalidOperationException()
    {
        var repository = new InMemoryPaymentRepository();
        var payment = new Payment(100m, "EGP");

        await repository.AddAsync(payment);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => repository.AddAsync(payment));
    }

    [Fact]
    public async Task AddAsync_NullPayment_ThrowsArgumentNullException()
    {
        var repository = new InMemoryPaymentRepository();

        await Assert.ThrowsAsync<ArgumentNullException>(
            () => repository.AddAsync(null!));
    }

    [Fact]
    public async Task AddAsync_CancelledToken_ThrowsOperationCanceledException()
    {
        var repository = new InMemoryPaymentRepository();
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => repository.AddAsync(new Payment(100m, "EGP"), cts.Token));
    }

    [Fact]
    public async Task UpdateAsync_ExistingPayment_UpdatesPayment()
    {
        var repository = new InMemoryPaymentRepository();
        var payment = new Payment(100m, "EGP");

        await repository.AddAsync(payment);
        payment.TransitionTo(PaymentStatus.FundsHeld);

        await repository.UpdateAsync(payment);

        var result = await repository.GetByIdAsync(payment.Id);

        Assert.NotNull(result);
        Assert.Equal(PaymentStatus.FundsHeld, result.Status);
    }

    [Fact]
    public async Task UpdateAsync_NonExistingPayment_ThrowsInvalidOperationException()
    {
        var repository = new InMemoryPaymentRepository();
        var payment = new Payment(100m, "EGP");

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => repository.UpdateAsync(payment));
    }

    [Fact]
    public async Task UpdateAsync_NullPayment_ThrowsArgumentNullException()
    {
        var repository = new InMemoryPaymentRepository();

        await Assert.ThrowsAsync<ArgumentNullException>(
            () => repository.UpdateAsync(null!));
    }

    [Fact]
    public async Task UpdateAsync_CancelledToken_ThrowsOperationCanceledException()
    {
        var repository = new InMemoryPaymentRepository();
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => repository.UpdateAsync(new Payment(100m, "EGP"), cts.Token));
    }

    [Fact]
    public async Task GetByIdAsync_ExistingPayment_ReturnsPayment()
    {
        var repository = new InMemoryPaymentRepository();
        var payment = new Payment(250m, "EGP");

        await repository.AddAsync(payment);

        var result = await repository.GetByIdAsync(payment.Id);

        Assert.NotNull(result);
        Assert.Equal(250m, result.Amount);
        Assert.Equal("EGP", result.Currency);
    }

    [Fact]
    public async Task GetByIdAsync_NonExistingPayment_ReturnsNull()
    {
        var repository = new InMemoryPaymentRepository();

        var result = await repository.GetByIdAsync(Guid.NewGuid());

        Assert.Null(result);
    }

    [Fact]
    public async Task GetByIdAsync_CancelledToken_ThrowsOperationCanceledException()
    {
        var repository = new InMemoryPaymentRepository();
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => repository.GetByIdAsync(Guid.NewGuid(), cts.Token));
    }
}
