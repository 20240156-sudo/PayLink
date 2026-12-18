
using Microsoft.EntityFrameworkCore;
using PayLink.API.PaymentCore.Application.Abstractions;
using PayLink.API.PaymentCore.Domain;

namespace PayLink.API.PaymentCore.Infrastructure.Persistence;

public sealed class EfPaymentRepository(
    PaymentCoreDbContext db) : IPaymentRepository
{
    public async Task AddAsync(
        Payment payment,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(payment);

        var row = ToRow(payment);

        db.Payments.Add(row);

        // Record the initial payment state.
        db.PaymentStatusHistory.Add(
            CreateHistoryEntry(
                payment.Id,
                fromStatus: null,
                toStatus: payment.Status,
                reason: "Payment created."));

        // Payment and its initial history are saved atomically.
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task UpdateAsync(
        Payment payment,
        CancellationToken cancellationToken = default)
        => UpdateAsync(payment, "SYSTEM", null, cancellationToken);

    public async Task UpdateAsync(
        Payment payment,
        string? changedBy,
        string? reason,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(payment);

        var row = await db.Payments
            .SingleOrDefaultAsync(
                x => x.Id == payment.Id,
                cancellationToken)
            ?? throw new InvalidOperationException(
                $"Payment {payment.Id} does not exist.");

        var previousStatus = Enum.Parse<PaymentStatus>(
            row.Status,
            ignoreCase: false);

        var currentStatus = payment.Status;

        Copy(payment, row);

        // Do not create duplicate history entries
        // when only non-status payment data changes.
        if (previousStatus != currentStatus)
        {
            db.PaymentStatusHistory.Add(
                CreateHistoryEntry(
                    payment.Id,
                    previousStatus,
                    currentStatus,
                    reason,
                    changedBy));
        }

        // Payment update and history insertion are atomic.
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<Payment?> GetByIdAsync(
        Guid paymentId,
        CancellationToken cancellationToken = default)
    {
        var row = await db.Payments
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == paymentId,
                cancellationToken);

        if (row is null)
            return null;

        return Payment.Restore(
            row.Id,
            row.CustomerId,
            row.ServiceId,
            row.BillerCode,
            row.Amount,
            row.FeeAmount,
            row.TotalAmount,
            row.BillerReference,
            row.Currency,
            row.CreatedAt,
            Enum.Parse<PaymentStatus>(row.Status));
    }

    public async Task<Payment?> GetByReferenceAsync(
        string reference,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(reference))
            return null;

        var trimmed = reference.Trim();

        PaymentRow? row = null;
        if (Guid.TryParse(trimmed, out var paymentId))
        {
            row = await db.Payments
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    x => x.Id == paymentId,
                    cancellationToken);
        }

        if (row is null)
        {
            row = await db.Payments
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x => x.BillerReference == trimmed,
                    cancellationToken);
        }

        if (row is null)
            return null;

        return Payment.Restore(
            row.Id,
            row.CustomerId,
            row.ServiceId,
            row.BillerCode,
            row.Amount,
            row.FeeAmount,
            row.TotalAmount,
            row.BillerReference,
            row.Currency,
            row.CreatedAt,
            Enum.Parse<PaymentStatus>(row.Status));
    }

    public async Task<IReadOnlyList<PaymentHistoryEntry>>
        GetHistoryAsync(
            Guid paymentId,
            CancellationToken cancellationToken = default)
    {
        return await db.PaymentStatusHistory
            .AsNoTracking()
            .Where(x => x.PaymentId == paymentId)
            .OrderBy(x => x.ChangedAt)
            .ThenBy(x => x.Id)
            .Select(x => new PaymentHistoryEntry(
                x.PaymentId,
                x.FromStatus == null
                    ? null
                    : Enum.Parse<PaymentStatus>(x.FromStatus),
                Enum.Parse<PaymentStatus>(x.ToStatus),
                x.ChangedAt,
                x.ChangedBy,
                x.Reason))
            .ToListAsync(cancellationToken);
    }

    private static PaymentStatusHistoryRow CreateHistoryEntry(
        Guid paymentId,
        PaymentStatus? fromStatus,
        PaymentStatus toStatus,
        string? reason,
        string? changedBy = "SYSTEM")
    {
        return new PaymentStatusHistoryRow
        {
            Id = Guid.NewGuid(),
            PaymentId = paymentId,
            FromStatus = fromStatus?.ToString(),
            ToStatus = toStatus.ToString(),
            ChangedAt = DateTime.UtcNow,
            ChangedBy = string.IsNullOrWhiteSpace(changedBy) ? "SYSTEM" : changedBy.Trim(),
            Reason = reason
        };
    }

    private static PaymentRow ToRow(Payment payment)
    {
        var row = new PaymentRow();

        Copy(payment, row);

        return row;
    }

    private static void Copy(
        Payment payment,
        PaymentRow row)
    {
        row.Id = payment.Id;
        row.CustomerId = payment.CustomerId;
        row.ServiceId = payment.ServiceId;
        row.BillerCode = payment.BillerCode;
        row.Amount = payment.Amount;
        row.FeeAmount = payment.FeeAmount;
        row.TotalAmount = payment.TotalAmount;
        row.Currency = payment.Currency;
        row.BillerReference = payment.BillerReference;
        row.Status = payment.Status.ToString();
        row.CreatedAt = payment.CreatedAt;
    }
}
