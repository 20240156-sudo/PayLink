using Microsoft.EntityFrameworkCore;
using PayLink.API.PaymentCore.Infrastructure.Persistence;

namespace PayLink.API.Reconciliation;

/// <summary>
/// Reads persisted Payment Core records for one biller and UTC settlement day.
/// The payment ID is the reference sent to the current Part C biller adapters.
/// </summary>
public sealed class EfPaymentRecordSource(PaymentCoreDbContext db) : IPaymentRecordSource
{
    public async Task<IReadOnlyList<PaymentRecord>> GetAsync(
        string billerCode,
        DateOnly day,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(billerCode))
            throw new ArgumentException("Biller code is required.", nameof(billerCode));

        var normalizedCode = billerCode.Trim().ToUpperInvariant();
        var startUtc = DateTime.SpecifyKind(day.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);
        var endUtc = startUtc.AddDays(1);

        var rows = await db.Payments
            .AsNoTracking()
            .Where(payment =>
                payment.BillerCode == normalizedCode &&
                payment.CreatedAt >= startUtc &&
                payment.CreatedAt < endUtc)
            .OrderBy(payment => payment.CreatedAt)
            .ToListAsync(ct);

        return rows.Select(payment => new PaymentRecord(
            payment.Id.ToString("N"),
            payment.Amount,
            payment.Status switch
            {
                "Completed" => RecordStatus.Completed,
                "Failed" => RecordStatus.Failed,
                "Refunded" => RecordStatus.Refunded,
                "Rejected" => RecordStatus.Failed,
                _ => RecordStatus.Unknown
            }))
            .ToArray();
    }
}
