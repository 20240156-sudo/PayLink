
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

    [Fact]
    public async Task AddAsync_RecordsInitialStatusHistory()
    {
        var repository = new InMemoryPaymentRepository();
        var payment = new Payment(100m, "EGP");

        await repository.AddAsync(payment);

        var history = await repository.GetHistoryAsync(payment.Id);
        var entry = Assert.Single(history);
        Assert.Equal(payment.Id, entry.PaymentId);
        Assert.Null(entry.FromStatus);
        Assert.Equal(PaymentStatus.Initiated, entry.ToStatus);
        Assert.Equal("SYSTEM", entry.ChangedBy);
        Assert.Equal("Payment created.", entry.Reason);
    }

    [Fact]
    public async Task UpdateAsync_RecordsGenuineTransitionsInOrder_AndSkipsUnchangedStatus()
    {
        var repository = new InMemoryPaymentRepository();
        var payment = new Payment(100m, "EGP");

        await repository.AddAsync(payment);

        // Updating non-status metadata must not create a duplicate history entry.
        payment.SetBillerReference("EXT-123");
        await repository.UpdateAsync(payment, "SYSTEM", "Metadata only");

        payment.TransitionTo(PaymentStatus.FundsHeld);
        await repository.UpdateAsync(payment, "SYSTEM", "Funds held");

        payment.TransitionTo(PaymentStatus.SentToBiller);
        await repository.UpdateAsync(payment, "SYSTEM", "Sent");

        payment.TransitionTo(PaymentStatus.Completed);
        await repository.UpdateAsync(payment, "BILLER_CALLBACK", "Confirmed");

        var history = await repository.GetHistoryAsync(payment.Id);
        Assert.Equal(4, history.Count);
        Assert.Equal(PaymentStatus.Initiated, history[0].ToStatus);
        Assert.Equal(PaymentStatus.FundsHeld, history[1].ToStatus);
        Assert.Equal(PaymentStatus.Initiated, history[1].FromStatus);
        Assert.Equal("Funds held", history[1].Reason);
        Assert.Equal(PaymentStatus.SentToBiller, history[2].ToStatus);
        Assert.Equal(PaymentStatus.Completed, history[3].ToStatus);
        Assert.Equal("BILLER_CALLBACK", history[3].ChangedBy);
        Assert.Equal("Confirmed", history[3].Reason);
    }

    [Fact]
    public async Task GetByReferenceAsync_FindsByGuidFormatsAndBillerReference()
    {
        var repository = new InMemoryPaymentRepository();
        var payment = new Payment(100m, "EGP");
        payment.SetBillerReference("ELEC-9988");

        await repository.AddAsync(payment);

        Assert.NotNull(await repository.GetByReferenceAsync(payment.Id.ToString("N")));
        Assert.NotNull(await repository.GetByReferenceAsync(payment.Id.ToString("D")));
        Assert.NotNull(await repository.GetByReferenceAsync("ELEC-9988"));
        Assert.Null(await repository.GetByReferenceAsync("MISSING-REF"));
        Assert.Null(await repository.GetByReferenceAsync("   "));
    }

    [Fact]
    public async Task GetHistoryAsync_ForUnknownPayment_ReturnsEmpty()
    {
        var repository = new InMemoryPaymentRepository();

        var history = await repository.GetHistoryAsync(Guid.NewGuid());

        Assert.Empty(history);
    }
}
