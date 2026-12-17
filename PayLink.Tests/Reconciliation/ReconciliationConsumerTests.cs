
using System.Reflection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PayLink.API.Messaging;
using PayLink.API.Reconciliation;

namespace PayLink.Tests.Reconciliation;

public class ReconciliationConsumerTests
{
    [Fact]
    public async Task HandleAsync_ValidSettlement_SavesReconciliationReport()
    {
        var paymentId = Guid.NewGuid();
        var day = new DateOnly(2026, 12, 17);

        var source = new FakePaymentRecordSource(
        [
            new PaymentRecord("P-1", 100m, RecordStatus.Completed),
            new PaymentRecord("P-2", 200m, RecordStatus.Completed)
        ]);

        var store = new ReportStore();

        var consumer = CreateConsumer(source, store);

        try
        {
            var message = new SettlementReceived(
                paymentId,
                "ELECTROCO",
                day,
                "reference,amount\r\nP-1,100\r\nP-3,300");

            await InvokeHandleAsync(consumer, message);

            var report = store.Find(paymentId);

            Assert.NotNull(report);
            Assert.Equal("ELECTROCO", report.BillerCode);
            Assert.Equal(day, report.Day);
            Assert.Equal(2, report.Differences.Count);

            Assert.Contains(report.Differences,
                d => d.Reference == "P-3" &&
                     d.Type == DifferenceType.MissingInPayLink);

            Assert.Contains(report.Differences,
                d => d.Reference == "P-2" &&
                     d.Type == DifferenceType.MissingAtBiller);

            Assert.Equal("ELECTROCO", source.LastBillerCode);
            Assert.Equal(day, source.LastDay);
        }
        finally
        {
            consumer.Dispose();
        }
    }

    [Fact]
    public async Task HandleAsync_InvalidCsv_ThrowsFormatExceptionAndDoesNotSaveReport()
    {
        var paymentId = Guid.NewGuid();
        var source = new FakePaymentRecordSource([]);
        var store = new ReportStore();

        var consumer = CreateConsumer(source, store);

        try
        {
            var message = new SettlementReceived(
                paymentId,
                "ELECTROCO",
                new DateOnly(2026, 12, 17),
                "invalid,header");

            await Assert.ThrowsAsync<FormatException>(
                () => InvokeHandleAsync(consumer, message));

            Assert.Null(store.Find(paymentId));
            Assert.Null(source.LastBillerCode);
        }
        finally
        {
            consumer.Dispose();
        }
    }

    private static ReconciliationConsumer CreateConsumer(
        FakePaymentRecordSource source,
        ReportStore store)
    {
        var connection = new RabbitMqConnection(
            Options.Create(new RabbitMqOptions()));

        return new ReconciliationConsumer(
            connection,
            source,
            store,
            NullLogger<ReconciliationConsumer>.Instance);
    }

    private static Task InvokeHandleAsync(
        ReconciliationConsumer consumer,
        SettlementReceived message)
    {
        var method = typeof(ReconciliationConsumer).GetMethod(
            "HandleAsync",
            BindingFlags.Instance | BindingFlags.NonPublic);

        Assert.NotNull(method);

        return (Task)method.Invoke(
            consumer,
            [message, CancellationToken.None])!;
    }

    private sealed class FakePaymentRecordSource(
        IReadOnlyList<PaymentRecord> records) : IPaymentRecordSource
    {
        public string? LastBillerCode { get; private set; }
        public DateOnly? LastDay { get; private set; }

        public Task<IReadOnlyList<PaymentRecord>> GetAsync(
            string billerCode,
            DateOnly day,
            CancellationToken ct = default)
        {
            LastBillerCode = billerCode;
            LastDay = day;

            return Task.FromResult(records);
        }
    }
}
