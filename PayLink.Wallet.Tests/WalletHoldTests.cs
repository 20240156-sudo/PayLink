using PayLink.Wallet.Domain;

namespace PayLink.Wallet.Tests;

public class WalletHoldTests
{
    [Fact]
    public void Hold_MoreThanAvailable_IsRejected()
    {
        var wallet = new WalletAccount();
        wallet.TopUp(100m, "top-1");

        Assert.Throws<InsufficientFundsException>(() => wallet.Hold(150m, "pay-1"));
    }

    [Fact]
    public void Hold_SameOperationIdTwice_HoldsOnlyOnce()
    {
        var wallet = new WalletAccount();
        wallet.TopUp(100m, "top-1");

        wallet.Hold(40m, "pay-1");
        wallet.Hold(40m, "pay-1");

        Assert.Equal(60m, wallet.Available);
        Assert.Equal(40m, wallet.Held);
    }

    [Fact]
    public void Release_ReturnsHeldMoneyToAvailable()
    {
        var wallet = new WalletAccount();
        wallet.TopUp(100m, "top-1");
        wallet.Hold(40m, "pay-1");

        var released = wallet.Release("pay-1");

        Assert.True(released);
        Assert.Equal(100m, wallet.Available);
        Assert.Equal(0m, wallet.Held);
    }

    
    [Fact]
    public void Release_Twice_ReleasesOnlyOnce()
    {
        var wallet = new WalletAccount();
        wallet.TopUp(100m, "top-1");
        wallet.Hold(40m, "pay-1");

        wallet.Release("pay-1");
        var secondRelease = wallet.Release("pay-1");

        Assert.False(secondRelease);
        Assert.Equal(100m, wallet.Available);
        Assert.Equal(0m, wallet.Held);
    }
    
}

