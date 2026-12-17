
using PayLink.API.Reconciliation;

namespace PayLink.Tests.Reconciliation;

public class ReportStoreTests
{
    [Fact]
    public void Save_ThenFind_ReturnsSavedReport()
    {
        var store = new ReportStore();
        var id = Guid.NewGuid();

        var report = new ReconciliationReport(
            id,
            "ELECTROCO",
            new DateOnly(2026, 12, 17),
            [
                new Difference(
                    "P-100",
                    DifferenceType.AmountMismatch,
                    "Amount does not match.")
            ]);

        store.Save(report);

        var result = store.Find(id);

        Assert.Same(report, result);
        Assert.Equal("ELECTROCO", result!.BillerCode);
        Assert.Single(result.Differences);
    }

    [Fact]
    public void Find_UnknownId_ReturnsNull()
    {
        var store = new ReportStore();

        var result = store.Find(Guid.NewGuid());

        Assert.Null(result);
    }

    [Fact]
    public void Save_ExistingId_ReplacesPreviousReport()
    {
        var store = new ReportStore();
        var id = Guid.NewGuid();
        var day = new DateOnly(2026, 12, 17);

        var first = new ReconciliationReport(
            id, "ELECTROCO", day, []);

        var updated = new ReconciliationReport(
            id,
            "AQUACO",
            day,
            [
                new Difference(
                    "P-200",
                    DifferenceType.MissingInPayLink,
                    "Payment not found.")
            ]);

        store.Save(first);
        store.Save(updated);

        var result = store.Find(id);

        Assert.Same(updated, result);
        Assert.Equal("AQUACO", result!.BillerCode);
        Assert.Single(result.Differences);
    }
}
