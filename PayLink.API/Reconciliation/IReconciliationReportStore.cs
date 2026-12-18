using System.Collections.Concurrent;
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
                CreatedAt = DateTime.UtcNow
            };
            db.ReconciliationReports.Add(row);
        }

        row.BillerCode = report.BillerCode.Trim().ToUpperInvariant();
        row.Day = report.Day;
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

/// <summary>Non-durable fallback for isolated development and tests without PostgreSQL.</summary>
public sealed class InMemoryReconciliationReportStore : IReconciliationReportStore
{
    private readonly ConcurrentDictionary<Guid, ReconciliationReport> _reports = new();

    public Task SaveAsync(ReconciliationReport report, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        _reports[report.Id] = report;
        return Task.CompletedTask;
    }

    public Task<ReconciliationReport?> FindAsync(Guid id, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        _reports.TryGetValue(id, out var report);
        return Task.FromResult(report);
    }
}
