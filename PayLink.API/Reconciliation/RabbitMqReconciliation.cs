using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using PayLink.API.Messaging;

namespace PayLink.API.Reconciliation;

public sealed record SettlementReceived(Guid Id, string BillerCode, DateOnly Day, string Csv);

public sealed record ReconciliationReport(
    Guid Id, string BillerCode, DateOnly Day, IReadOnlyList<Difference> Differences);

// In memory: reports are lost on restart. A table replaces this later.
public sealed class ReportStore
{
    private readonly ConcurrentDictionary<Guid, ReconciliationReport> _reports = new();

    public void Save(ReconciliationReport report) => _reports[report.Id] = report;

    public ReconciliationReport? Find(Guid id) => _reports.GetValueOrDefault(id);
}

public sealed class ReconciliationConsumer(
    RabbitMqConnection connection,
    IServiceScopeFactory scopeFactory,
    ReportStore store,
    ILogger<ReconciliationConsumer> logger)
    : QueueConsumer<SettlementReceived>(connection, Queues.SettlementReceived, logger)
{
    protected override async Task HandleAsync(SettlementReceived message, CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var source = scope.ServiceProvider.GetRequiredService<IPaymentRecordSource>();
        var settled = SettlementFile.Parse(message.Csv);
        var records = await source.GetAsync(message.BillerCode, message.Day, ct);
        var differences = Reconciler.Compare(records, settled);

        store.Save(new ReconciliationReport(message.Id, message.BillerCode, message.Day, differences));
        logger.LogInformation("Reconciliation {Id}: {Count} differences", message.Id, differences.Count);
    }
}
