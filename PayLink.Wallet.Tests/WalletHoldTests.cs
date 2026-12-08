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

    
}

