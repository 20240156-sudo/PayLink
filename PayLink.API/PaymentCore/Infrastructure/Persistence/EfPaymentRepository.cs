using Microsoft.EntityFrameworkCore;
using PayLink.API.PaymentCore.Application.Abstractions;
using PayLink.API.PaymentCore.Domain;

namespace PayLink.API.PaymentCore.Infrastructure.Persistence;

public sealed class EfPaymentRepository(PaymentCoreDbContext db) : IPaymentRepository
{
    public async Task AddAsync(Payment payment, CancellationToken cancellationToken = default)
    {
        db.Payments.Add(ToRow(payment));
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(Payment payment, CancellationToken cancellationToken = default)
    {
        var row = await db.Payments.SingleOrDefaultAsync(x => x.Id == payment.Id, cancellationToken)
            ?? throw new InvalidOperationException($"Payment {payment.Id} does not exist.");
        Copy(payment, row);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<Payment?> GetByIdAsync(Guid paymentId, CancellationToken cancellationToken = default)
    {
        var row = await db.Payments.AsNoTracking().SingleOrDefaultAsync(x => x.Id == paymentId, cancellationToken);
        return row is null ? null : Payment.Restore(row.Id, row.CustomerId, row.ServiceId,
            row.BillerCode, row.Amount, row.FeeAmount, row.TotalAmount, row.BillerReference,
            row.Currency, row.CreatedAt, Enum.Parse<PaymentStatus>(row.Status));
    }

    private static PaymentRow ToRow(Payment p)
    {
        var row = new PaymentRow();
        Copy(p, row);
        return row;
    }

    private static void Copy(Payment p, PaymentRow row)
    {
        row.Id = p.Id;
        row.CustomerId = p.CustomerId;
        row.ServiceId = p.ServiceId;
        row.BillerCode = p.BillerCode;
        row.Amount = p.Amount;
        row.FeeAmount = p.FeeAmount;
        row.TotalAmount = p.TotalAmount;
        row.Currency = p.Currency;
        row.BillerReference = p.BillerReference;
        row.Status = p.Status.ToString();
        row.CreatedAt = p.CreatedAt;
    }
}
