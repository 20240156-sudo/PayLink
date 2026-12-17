using PayLink.API.PaymentCore.Domain;

namespace PayLink.API.PaymentCore.Application.Abstractions;

public interface IPaymentRepository
{
    Task AddAsync(
        Payment payment,
        CancellationToken cancellationToken = default);

    Task UpdateAsync(
        Payment payment,
        CancellationToken cancellationToken = default);

    Task<Payment?> GetByIdAsync(
        Guid paymentId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Payment>> GetByBillerAndDayAsync(string billerCode, DateOnly day, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Payment>>([]);

    Task<IReadOnlyList<Payment>> GetUnknownBillerPaymentsAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Payment>>([]);
}
