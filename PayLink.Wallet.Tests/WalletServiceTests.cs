using PayLink.Wallet.Application;
using PayLink.Wallet.Domain;

namespace PayLink.Wallet.Tests;

public class FakeWalletRepository : IWalletRepository
{
    private readonly Dictionary<Guid, WalletAccount> _byCustomer = new();
    public void Add(Guid customerId, WalletAccount w) => _byCustomer[customerId] = w;
    public WalletAccount? FindByCustomerId(Guid customerId)
        => _byCustomer.TryGetValue(customerId, out var w) ? w : null;
    public void Save(WalletAccount wallet) { }   // objects are shared in memory
}

public class WalletServiceTests
{
    private readonly FakeWalletRepository _repo = new();
    private readonly Guid _customer = Guid.NewGuid();
    private WalletAccount? _wallet;

    private WalletService Service() => new(_repo);

    private void GivenWallet()
    {
        _wallet = new WalletAccount
        {
            Id = Guid.NewGuid(),
            OwnerType = WalletOwnerType.Customer,
            CustomerId = _customer
        };
        _repo.Add(_customer, _wallet);
    }

    [Fact]
    public void TopUp_AddsToBalance()
    {
        GivenWallet();

        var result = Service().TopUp(_customer, 100m, "op-1");

        Assert.True(result.Success);
        Assert.Equal(100m, result.Balance);
    }

    [Fact]
    public void TopUp_SameOperationTwice_CreditsOnce()
    {
        GivenWallet();
        Service().TopUp(_customer, 100m, "op-1");

        var second = Service().TopUp(_customer, 100m, "op-1");

        Assert.Equal(100m, second.Balance);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void TopUp_NonPositiveAmount_IsRejected(decimal amount)
    {
        GivenWallet();

        var result = Service().TopUp(_customer, amount, "op-1");

        Assert.False(result.Success);
        Assert.Equal("INVALID_AMOUNT", result.Error);
    }

    [Fact]
    public void TopUp_UnknownCustomer_IsRejected()
    {
        var result = Service().TopUp(Guid.NewGuid(), 50m, "op-1");

        Assert.False(result.Success);
        Assert.Equal("WALLET_NOT_FOUND", result.Error);
    }

    [Fact]
    public void GetBalance_UnknownCustomer_ReturnsNull()
    {
        Assert.Null(Service().GetBalance(Guid.NewGuid()));
    }

    [Fact]
    public void GetBalance_AfterTopUps_ReturnsTotal()
    {
        GivenWallet();
        Service().TopUp(_customer, 100m, "op-1");
        Service().TopUp(_customer, 50m, "op-2");

        Assert.Equal(150m, Service().GetBalance(_customer));
    }

    [Fact]
    public void GetHistory_ListsNewestFirst()
    {
        GivenWallet();
        Service().TopUp(_customer, 100m, "op-1");
        Service().TopUp(_customer, 50m, "op-2");

        var history = Service().GetHistory(_customer)!;

        Assert.Equal(2, history.Count);
        Assert.Same(_wallet!.Entries.Last(), history[0]);   // last added = first shown
    }
}