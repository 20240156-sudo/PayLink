using PayLink.Wallet.Domain;

namespace PayLink.Wallet.Tests;

public class WalletPaymentReferenceTests
{
    private static WalletAccount FundedWallet()
    {
        var wallet = new WalletAccount();
        wallet.TopUp(500m, "topup-1");
        return wallet;
    }

    [Fact]
    public void Hold_StampsThePaymentReference()
    {
        var wallet = FundedWallet();

        wallet.Hold(100m, "op-1", "pay-1");

        var entries = wallet.Entries.Where(e => e.EntryType == LedgerEntryType.Hold).ToList();
        Assert.NotEmpty(entries);
        Assert.All(entries, e => Assert.Equal("pay-1", e.PaymentReference));
    }

    [Fact]
    public void Release_StampsThePaymentReference()
    {
        var wallet = FundedWallet();
        wallet.Hold(100m, "op-1", "pay-1");

        wallet.Release("op-1", "pay-1");

        var entries = wallet.Entries.Where(e => e.EntryType == LedgerEntryType.HoldRelease).ToList();
        Assert.NotEmpty(entries);
        Assert.All(entries, e => Assert.Equal("pay-1", e.PaymentReference));
    }

    [Fact]
    public void Settle_StampsThePaymentReference()
    {
        var wallet = FundedWallet();
        wallet.Hold(100m, "op-1", "pay-1");

        wallet.Settle("op-1", "pay-1");

        var entries = wallet.Entries.Where(e => e.EntryType == LedgerEntryType.FinalCharge).ToList();
        Assert.NotEmpty(entries);
        Assert.All(entries, e => Assert.Equal("pay-1", e.PaymentReference));
    }

    [Fact]
    public void Commission_StampsThePaymentReference()
    {
        var wallet = new WalletAccount { OwnerType = WalletOwnerType.Agent };

        wallet.CreditCommission(2.50m, 0.40m, "op-1", "pay-1");

        var entries = wallet.Entries.Where(e => e.EntryType == LedgerEntryType.AgentCommission).ToList();
        Assert.NotEmpty(entries);
        Assert.All(entries, e => Assert.Equal("pay-1", e.PaymentReference));
    }
}