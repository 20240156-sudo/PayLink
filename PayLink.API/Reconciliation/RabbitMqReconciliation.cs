
using System.Collections.Concurrent;
using PayLink.API.Messaging;
using Microsoft.Extensions.DependencyInjection;

namespace PayLink.API.Reconciliation;

public sealed record SettlementReceived(
    Guid Id, string BillerCode, DateOnly Day, string Csv);

public sealed record ReconciliationReport(
    Guid Id, string BillerCode, DateOnly Day,
    IReadOnlyList<Difference> Differences);

public sealed class ReportStore
{
    private readonly ConcurrentDictionary<Guid, ReconciliationReport> _reports = new();

    public void Save(ReconciliationReport report) => _reports[report.Id] = report;

    public ReconciliationReport? Find(Guid id) =>
        _reports.GetValueOrDefault(id);
}

public sealed class ReconciliationConsumer
    : QueueConsumer<SettlementReceived>
{
    private readonly IPaymentRecordSource? _testSource;
    private readonly ReportStore? _testStore;
    private readonly IServiceScopeFactory? _scopeFactory;
    private readonly ILogger<ReconciliationConsumer> _logger;

    // Backward-compatible constructor for existing tests.
    public ReconciliationConsumer(
        RabbitMqConnection connection,
        IPaymentRecordSource source,
        ReportStore store,
        ILogger<ReconciliationConsumer> logger)
        : base(connection, Queues.SettlementReceived, logger)
    {
        _testSource = source;
        _testStore = store;
        _logger = logger;
    }

    // Production constructor: scoped services are resolved per message.
    public ReconciliationConsumer(
        RabbitMqConnection connection,
        IServiceScopeFactory scopeFactory,
        ILogger<ReconciliationConsumer> logger)
        : base(connection, Queues.SettlementReceived, logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task HandleAsync(
        SettlementReceived message, CancellationToken ct)
    {
        var settled = SettlementFile.Parse(message.Csv);

        IReadOnlyList<PaymentRecord> records;
        ReconciliationReport report;

        if (_scopeFactory is not null)
        {
            await using var scope = _scopeFactory.CreateAsyncScope();

            var source = scope.ServiceProvider
                .GetRequiredService<IPaymentRecordSource>();

            var store = scope.ServiceProvider
                .GetRequiredService<IReconciliationReportStore>();

            records = await source.GetAsync(message.BillerCode, message.Day, ct);

            var differences = Reconciler.Compare(records, settled);

            report = new ReconciliationReport(
                message.Id, message.BillerCode, message.Day, differences);

            await store.SaveAsync(report, ct);
        }
        else
        {
            records = await _testSource!.GetAsync(
                message.BillerCode, message.Day, ct);

            var differences = Reconciler.Compare(records, settled);

            report = new ReconciliationReport(
                message.Id, message.BillerCode, message.Day, differences);

            _testStore!.Save(report);
        }

        _logger.LogInformation(
            "Reconciliation {Id}: {Count} differences",
            message.Id, report.Differences.Count);
    }
}
