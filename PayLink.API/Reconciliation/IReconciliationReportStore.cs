using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using PayLink.API.PaymentCore.Infrastructure.Persistence;

namespace PayLink.API.Reconciliation;

public interface IReconciliationReportStore
{
    Task SaveAsync(ReconciliationReport report, CancellationToken ct = default);
    Task<ReconciliationReport?> FindAsync(Guid id, CancellationToken ct = default);
}

public sealed class EfReconciliationReportStore(PaymentCoreDbContext db)
    : IReconciliationReportStore
{
    public async Task SaveAsync(
        ReconciliationReport report,
        CancellationToken ct = default)
    {
        var row = await db.ReconciliationReports.FindAsync(
            new object[] { report.Id }, ct);

        if (row is null)
        {
            row = new ReconciliationReportRow
            {
                Id = report.Id,
                BillerCode = report.BillerCode,
                Day = report.Day,
                CreatedAt = DateTime.UtcNow
            };

            db.ReconciliationReports.Add(row);
        }

        row.DifferencesJson = JsonSerializer.Serialize(report.Differences);

        await db.SaveChangesAsync(ct);
    }

    public async Task<ReconciliationReport?> FindAsync(
        Guid id,
        CancellationToken ct = default)
    {
        var row = await db.ReconciliationReports
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id, ct);

        if (row is null)
            return null;

        var differences =
            JsonSerializer.Deserialize<List<Difference>>(row.DifferencesJson) ?? [];

        return new ReconciliationReport(
            row.Id, row.BillerCode, row.Day, differences);
    }
}
