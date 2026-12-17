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


    public Task<IReadOnlyList<Payment>> GetByBillerAndDayAsync(string billerCode, DateOnly day, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var start = day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var end = start.AddDays(1);
        IReadOnlyList<Payment> matches = _payments.Values
            .Where(p => string.Equals(p.BillerCode, billerCode, StringComparison.OrdinalIgnoreCase) && p.CreatedAt >= start && p.CreatedAt < end)
            .ToList();
        return Task.FromResult(matches);
    }


    public Task<IReadOnlyList<Payment>> GetUnknownBillerPaymentsAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyList<Payment> matches = _payments.Values
            .Where(p => p.Status == PaymentStatus.Unknown && p.BillerSubmitted)
            .ToList();
        return Task.FromResult(matches);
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
