using PayLink.API.PaymentCore.Application.Abstractions;
using PayLink.API.PaymentCore.Domain;
using PayLink.API.Reconciliation;

namespace PayLink.API.PaymentCore.Infrastructure.Integration;

public sealed class PaymentRecordSource(IPaymentRepository payments) : IPaymentRecordSource
{
    public async Task<IReadOnlyList<PaymentRecord>> GetAsync(string billerCode, DateOnly day, CancellationToken ct = default)
    {
        var rows = await payments.GetByBillerAndDayAsync(billerCode, day, ct);
        return rows.Select(p => new PaymentRecord(p.Id.ToString("D"), p.Amount, p.Status switch
        {
            PaymentStatus.Completed => RecordStatus.Completed,
            PaymentStatus.Refunded => RecordStatus.Refunded,
            PaymentStatus.Failed or PaymentStatus.Rejected => RecordStatus.Failed,
            _ => RecordStatus.Unknown
        })).ToList();
    }
}
