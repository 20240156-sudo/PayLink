using System.Collections.Concurrent;
using PayLink.API.PaymentCore.Application.Abstractions;
using PayLink.API.PaymentCore.Domain;

namespace PayLink.API.PaymentCore.Infrastructure;

public sealed class InMemoryPaymentRepository : IPaymentRepository
{
    private readonly ConcurrentDictionary<Guid, Payment> _payments = new();

    public Task AddAsync(
        Payment payment,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        ArgumentNullException.ThrowIfNull(payment);

        if (!_payments.TryAdd(payment.Id, payment))
        {
            throw new InvalidOperationException(
                $"Payment {payment.Id} already exists.");
        }

        return Task.CompletedTask;
    }

    public Task UpdateAsync(
        Payment payment,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        ArgumentNullException.ThrowIfNull(payment);

        if (!_payments.ContainsKey(payment.Id))
        {
            throw new InvalidOperationException(
                $"Payment {payment.Id} does not exist.");
        }

        _payments[payment.Id] = payment;

        return Task.CompletedTask;
    }

    public Task<Payment?> GetByIdAsync(
        Guid paymentId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        _payments.TryGetValue(paymentId, out var payment);

        return Task.FromResult(payment);
    }
}
