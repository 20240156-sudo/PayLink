using PayLink.Wallet.Domain;

namespace PayLink.Wallet.Tests;

public class WalletCommissionTests
{
    [Fact]
    public void Commission_Is40PercentOfFee_CreditedToAvailable()
    {
        var agent = new WalletAccount();

        var credited = agent.CreditCommission(2.50m, 0.40m, "pay-1");

        Assert.Equal(1.00m, credited);
        Assert.Equal(1.00m, agent.Available);
    }

    [Theory]
    [InlineData(1.51, 0.60)]   // 0.604 rounds down
    [InlineData(1.99, 0.80)]   // 0.796 rounds up
    public void Commission_IsRoundedToTwoDecimals(double fee, double expected)
    {
        var agent = new WalletAccount();

        var credited = agent.CreditCommission((decimal)fee, 0.40m, "pay-1");

        Assert.Equal((decimal)expected, credited);
    }

    [Fact]
    public void Commission_ZeroFee_CreditsNothing()
    {
        var agent = new WalletAccount();

        var credited = agent.CreditCommission(0m, 0.40m, "pay-1");

        Assert.Equal(0m, credited);
        Assert.Empty(agent.Entries);
    }

    [Fact]
    public void Commission_SamePaymentTwice_CreditedOnlyOnce()
    {
        var agent = new WalletAccount();

        agent.CreditCommission(2.50m, 0.40m, "pay-1");
        var second = agent.CreditCommission(2.50m, 0.40m, "pay-1");

        Assert.Equal(0m, second);
        Assert.Equal(1.00m, agent.Available);
    }
}