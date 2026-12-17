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
}
