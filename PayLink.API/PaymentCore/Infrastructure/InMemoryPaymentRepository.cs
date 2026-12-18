
using PayLink.API.PaymentCore.Application.Abstractions;
using PayLink.API.PaymentCore.Domain;

namespace PayLink.API.PaymentCore.Infrastructure;

public sealed class InMemoryPaymentRepository : IPaymentRepository
{
    private readonly object _sync = new();

    private readonly Dictionary<Guid, Payment> _payments = new();

    private readonly Dictionary<Guid, PaymentStatus> _lastKnownStatuses = new();

    private readonly Dictionary<Guid, List<PaymentHistoryEntry>> _history = new();

    public Task AddAsync(
        Payment payment,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        ArgumentNullException.ThrowIfNull(payment);

        lock (_sync)
        {
            if (_payments.ContainsKey(payment.Id))
            {
                throw new InvalidOperationException(
                    $"Payment {payment.Id} already exists.");
            }

            _payments.Add(payment.Id, payment);
            _lastKnownStatuses.Add(payment.Id, payment.Status);

            _history.Add(
                payment.Id,
                new List<PaymentHistoryEntry>
                {
                    new(
                        payment.Id,
                        null,
                        payment.Status,
                        DateTime.UtcNow,
                        "SYSTEM",
                        "Payment created.")
                });
        }

        return Task.CompletedTask;
    }

    public Task UpdateAsync(
        Payment payment,
        CancellationToken cancellationToken = default)
        => UpdateAsync(payment, "SYSTEM", null, cancellationToken);

    public Task UpdateAsync(
        Payment payment,
        string? changedBy,
        string? reason,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        ArgumentNullException.ThrowIfNull(payment);

        lock (_sync)
        {
            if (!_payments.ContainsKey(payment.Id))
            {
                throw new InvalidOperationException(
                    $"Payment {payment.Id} does not exist.");
            }

            var previousStatus = _lastKnownStatuses[payment.Id];

            if (previousStatus != payment.Status)
            {
                _history[payment.Id].Add(
                    new PaymentHistoryEntry(
                        payment.Id,
                        previousStatus,
                        payment.Status,
                        DateTime.UtcNow,
                        string.IsNullOrWhiteSpace(changedBy) ? "SYSTEM" : changedBy.Trim(),
                        reason));

                _lastKnownStatuses[payment.Id] = payment.Status;
            }

            _payments[payment.Id] = payment;
        }

        return Task.CompletedTask;
    }

    public Task<Payment?> GetByIdAsync(
        Guid paymentId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (_sync)
        {
            _payments.TryGetValue(paymentId, out var payment);

            return Task.FromResult(payment);
        }
    }

    public Task<Payment?> GetByReferenceAsync(
        string reference,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(reference))
            return Task.FromResult<Payment?>(null);

        var trimmed = reference.Trim();

        lock (_sync)
        {
            if (Guid.TryParse(trimmed, out var paymentId) &&
                _payments.TryGetValue(paymentId, out var byId))
            {
                return Task.FromResult<Payment?>(byId);
            }

            var byBillerRef = _payments.Values.FirstOrDefault(p =>
                string.Equals(p.BillerReference, trimmed, StringComparison.Ordinal));

            return Task.FromResult(byBillerRef);
        }
    }

    public Task<IReadOnlyList<PaymentHistoryEntry>> GetHistoryAsync(
        Guid paymentId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (_sync)
        {
            IReadOnlyList<PaymentHistoryEntry> result =
                _history.TryGetValue(paymentId, out var entries)
                    ? entries.ToList()
                    : Array.Empty<PaymentHistoryEntry>();

            return Task.FromResult(result);
        }
    }
}
