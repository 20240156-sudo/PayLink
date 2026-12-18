using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PayLink.API.PaymentCore.Domain;
using PayLink.API.Reconciliation;

namespace PayLink.API.PaymentCore.Infrastructure;

public sealed class EfPaymentRecordSource : IPaymentRecordSource
{
    private readonly IServiceScopeFactory _scopeFactory;

    public EfPaymentRecordSource(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
    }

    public async Task<IReadOnlyList<PaymentRecord>> GetAsync(
        string billerCode,
        DateOnly day,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(billerCode))
            return [];

        var startUtc = day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var endUtc = startUtc.AddDays(1);
        var normalizedBiller = billerCode.Trim().ToUpperInvariant();

        await using var scope = _scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PaymentDbContext>();

        var rows = await db.Payments
            .AsNoTracking()
            .Where(p =>
                p.BillerCode.ToUpper() == normalizedBiller &&
                p.CreatedAt >= startUtc &&
                p.CreatedAt < endUtc)
            .OrderBy(p => p.CreatedAt)
            .ToListAsync(ct);

        return rows
            .Select(r => new PaymentRecord(
                r.Id.ToString(),
                r.Amount,
                MapStatus(r.Status)))
            .ToList();
    }

    private static RecordStatus MapStatus(PaymentStatus status) =>
        status switch
        {
            PaymentStatus.Completed => RecordStatus.Completed,
            PaymentStatus.Refunded => RecordStatus.Refunded,
            PaymentStatus.Failed or PaymentStatus.Rejected => RecordStatus.Failed,
            _ => RecordStatus.Unknown
        };
}
