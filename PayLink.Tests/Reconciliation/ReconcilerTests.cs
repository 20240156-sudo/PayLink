
using System.Globalization;
using PayLink.API.Reconciliation;

namespace PayLink.Tests.Reconciliation;

public class ReconcilerTests
{
    [Fact]
    public void FailedPaymentInSettlementFile_IsFlagged()
    {
        PaymentRecord[] records = [new("P-1", 350m, RecordStatus.Failed)];
        var settled = SettlementFile.Parse("reference,amount\r\nP-1,350.00\r\n");

        var difference = Assert.Single(Reconciler.Compare(records, settled));

        Assert.Equal("P-1", difference.Reference);
        Assert.Equal(DifferenceType.StatusMismatch, difference.Type);
    }

    [Fact]
    public void MatchingCompletedPayment_HasNoDifference()
    {
        PaymentRecord[] records = [new("P-1", 350m, RecordStatus.Completed)];

        Assert.Empty(Reconciler.Compare(records, [new("P-1", 350.00m)]));
    }

    [Fact]
    public void SettlementPaymentMissingInPayLink_IsFlagged()
    {
        var differences = Reconciler.Compare(
            [],
            [new("P-100", 200m)]);

        var difference = Assert.Single(differences);
        Assert.Equal(DifferenceType.MissingInPayLink, difference.Type);
        Assert.Equal("P-100", difference.Reference);
    }

    [Fact]
    public void CompletedPaymentMissingAtBiller_IsFlagged()
    {
        PaymentRecord[] records =
        [
            new("P-1", 100m, RecordStatus.Completed)
        ];

        var difference = Assert.Single(Reconciler.Compare(records, []));

        Assert.Equal(DifferenceType.MissingAtBiller, difference.Type);
        Assert.Equal("P-1", difference.Reference);
    }

    [Fact]
    public void DuplicateSettlementReference_IsFlagged()
    {
        PaymentRecord[] records =
        [
            new("P-1", 100m, RecordStatus.Completed)
        ];

        var differences = Reconciler.Compare(records,
        [
            new("P-1", 100m),
            new("P-1", 100m)
        ]);

        var difference = Assert.Single(differences);
        Assert.Equal(DifferenceType.DuplicateInFile, difference.Type);
    }

    [Fact]
    public void AmountMismatch_IsFlagged()
    {
        PaymentRecord[] records =
        [
            new("P-1", 100m, RecordStatus.Completed)
        ];

        var difference = Assert.Single(
            Reconciler.Compare(records, [new("P-1", 150m)]));

        Assert.Equal(DifferenceType.AmountMismatch, difference.Type);
    }

    [Fact]
    public void FailedPaymentWithDifferentAmount_ReportsBothDifferences()
    {
        PaymentRecord[] records =
        [
            new("P-1", 100m, RecordStatus.Failed)
        ];

        var differences = Reconciler.Compare(records, [new("P-1", 150m)]);

        Assert.Equal(2, differences.Count);
        Assert.Contains(differences, d => d.Type == DifferenceType.StatusMismatch);
        Assert.Contains(differences, d => d.Type == DifferenceType.AmountMismatch);
    }

    [Theory]
    [InlineData(RecordStatus.Failed)]
    [InlineData(RecordStatus.Refunded)]
    [InlineData(RecordStatus.Unknown)]
    public void NonCompletedPaymentMissingAtBiller_IsNotReported(
        RecordStatus status)
    {
        PaymentRecord[] records = [new("P-1", 100m, status)];

        Assert.Empty(Reconciler.Compare(records, []));
    }

    [Fact]
    public void DuplicatePaymentReferencesInPayLink_AreReported()
    {
        PaymentRecord[] records =
        [
            new("P-1", 100m, RecordStatus.Completed),
            new("P-1", 100m, RecordStatus.Completed)
        ];

        var difference = Assert.Single(Reconciler.Compare(records, []));

        Assert.Equal("P-1", difference.Reference);
        Assert.Equal(DifferenceType.DuplicateInPayLink, difference.Type);
    }

    [Fact]
    public void EmptySettlementFileWithValidHeader_ReturnsNoLines()
    {
        var result = SettlementFile.Parse("reference,amount\r\n");

        Assert.Empty(result);
    }

    [Fact]
    public void SettlementFileWithInvalidHeader_ThrowsFormatException()
    {
        Assert.Throws<FormatException>(
            () => SettlementFile.Parse("id,value\r\nP-1,100"));
    }

    [Fact]
    public void SettlementFileWithInvalidAmount_ThrowsFormatException()
    {
        Assert.Throws<FormatException>(
            () => SettlementFile.Parse("reference,amount\r\nP-1,abc"));
    }

    [Fact]
    public void SettlementFileWithMissingAmount_ThrowsFormatException()
    {
        Assert.Throws<FormatException>(
            () => SettlementFile.Parse("reference,amount\r\nP-1"));
    }

    [Fact]
    public void SettlementFileWithEmptyReference_ThrowsFormatException()
    {
        Assert.Throws<FormatException>(
            () => SettlementFile.Parse("reference,amount\r\n,100"));
    }

    [Fact]
    public void SettlementFileUsesInvariantDecimalFormat()
    {
        var originalCulture = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");

            var result = SettlementFile.Parse(
                "reference,amount\r\nP-1,123.45");

            Assert.Equal(123.45m, Assert.Single(result).Amount);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }
}
