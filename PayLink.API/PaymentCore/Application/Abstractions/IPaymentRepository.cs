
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

    Task UpdateAsync(
        Payment payment,
        string? changedBy,
        string? reason,
        CancellationToken cancellationToken = default)
        => UpdateAsync(payment, cancellationToken);

    Task<Payment?> GetByIdAsync(
        Guid paymentId,
        CancellationToken cancellationToken = default);

    Task<Payment?> GetByReferenceAsync(
        string reference,
        CancellationToken cancellationToken = default)
        => Guid.TryParse(reference, out var paymentId)
            ? GetByIdAsync(paymentId, cancellationToken)
            : Task.FromResult<Payment?>(null);

    Task<IReadOnlyList<PaymentHistoryEntry>> GetHistoryAsync(
        Guid paymentId,
        CancellationToken cancellationToken = default);
}
