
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

    Task<IReadOnlyList<PaymentHistoryEntry>> GetHistoryAsync(
        Guid paymentId,
        CancellationToken cancellationToken = default);
}
