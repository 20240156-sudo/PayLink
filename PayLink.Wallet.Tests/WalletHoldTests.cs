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
}