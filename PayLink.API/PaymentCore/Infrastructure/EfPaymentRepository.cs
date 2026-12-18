using Microsoft.EntityFrameworkCore;
using PayLink.API.PaymentCore.Application.Abstractions;
using PayLink.API.PaymentCore.Domain;

namespace PayLink.API.PaymentCore.Infrastructure;

public sealed class EfPaymentRepository : IPaymentRepository
{
    private readonly PaymentDbContext _db;

    public EfPaymentRepository(PaymentDbContext db)
    {
        _db = db;
    }

    public async Task AddAsync(
        Payment payment,
        CancellationToken cancellationToken = default)
    {
        _db.Payments.Add(ToRow(payment));

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(
        Payment payment,
        CancellationToken cancellationToken = default)
    {
        var row = await _db.Payments
            .FirstOrDefaultAsync(
                p => p.Id == payment.Id,
                cancellationToken);

        if (row is null)
        {
            throw new InvalidOperationException(
                $"Payment {payment.Id} was not found.");
        }

        row.Amount = payment.Amount;
        row.Currency = payment.Currency;
        row.Status = payment.Status;
        row.CustomerId = payment.CustomerId;
        row.BillerId = payment.BillerId;
        row.ServiceId = payment.ServiceId;
        row.AgentId = payment.AgentId;
        row.BillerCode = payment.BillerCode;
        row.FeeAmount = payment.FeeAmount;
        row.CustomerContact = payment.CustomerContact;
        row.BillerReference = payment.BillerReference;
        row.FailureReason = payment.FailureReason;

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<Payment?> GetByIdAsync(
        Guid paymentId,
        CancellationToken cancellationToken = default)
    {
        var row = await _db.Payments
            .AsNoTracking()
            .FirstOrDefaultAsync(
                p => p.Id == paymentId,
                cancellationToken);

        if (row is null)
            return null;

        return Payment.Restore(
            row.Id,
            row.Amount,
            row.Currency,
            row.CreatedAt,
            row.Status,
            row.CustomerId,
            row.BillerId,
            row.ServiceId,
            row.AgentId,
            row.BillerCode,
            row.FeeAmount,
            row.CustomerContact,
            row.BillerReference,
            row.FailureReason);
    }

    private static PaymentRow ToRow(Payment payment)
    {
        return new PaymentRow
        {
            Id = payment.Id,
            Amount = payment.Amount,
            Currency = payment.Currency,
            Status = payment.Status,
            CreatedAt = payment.CreatedAt,
            CustomerId = payment.CustomerId,
            BillerId = payment.BillerId,
            ServiceId = payment.ServiceId,
            AgentId = payment.AgentId,
            BillerCode = payment.BillerCode,
            FeeAmount = payment.FeeAmount,
            CustomerContact = payment.CustomerContact,
            BillerReference = payment.BillerReference,
            FailureReason = payment.FailureReason
        };
    }
}
