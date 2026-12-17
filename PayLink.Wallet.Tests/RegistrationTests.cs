using PayLink.Wallet.Application;
using PayLink.Wallet.Domain;

namespace PayLink.Wallet.Tests;

// A pretend filing cabinet kept in memory, so tests do not need a database
public class FakeCustomerRepository : ICustomerRepository
{
    public List<Customer> Customers { get; } = new();
    public List<WalletAccount> Wallets { get; } = new();
    public bool PhoneExists(string phoneNumber) => Customers.Any(c => c.PhoneNumber == phoneNumber);
    public void Add(Customer customer, WalletAccount wallet) { Customers.Add(customer); Wallets.Add(wallet); }
}

public class RegistrationTests
{
    private readonly FakeCustomerRepository _repo = new();
    private RegistrationService Service() => new(_repo);

    [Fact]
    public void Register_ValidData_CreatesBasicCustomerWithEmptyWallet()
    {
        var result = Service().Register("Sara", "01012345678", "secret123");

        Assert.True(result.Success);
        Assert.Equal(VerificationLevel.Basic, result.Customer!.VerificationLevel);
        Assert.Equal(AccountStatus.Active, result.Customer.Status);
        Assert.Equal(0m, result.Wallet!.Available);
        Assert.Equal(0m, result.Wallet.Held);
        Assert.Equal(result.Customer.Id, result.Wallet.CustomerId);
    }

    [Fact]
    public void Register_StoresPasswordAsHash_NotPlainText()
    {
        var result = Service().Register("Sara", "01012345678", "secret123");

        Assert.NotEqual("secret123", result.Customer!.PasswordHash);
        Assert.True(PasswordHasher.Verify("secret123", result.Customer.PasswordHash));
        Assert.False(PasswordHasher.Verify("wrong", result.Customer.PasswordHash));
    }

    [Fact]
    public void Register_DuplicatePhone_IsRejected_AndCreatesNothingNew()
    {
        var service = Service();
        service.Register("Sara", "01012345678", "secret123");

        var second = service.Register("Mona", "01012345678", "other456");

        Assert.False(second.Success);
        Assert.Equal("PHONE_ALREADY_REGISTERED", second.Error);
        Assert.Single(_repo.Customers);
    }

    [Theory]
    [InlineData("", "01012345678", "secret123")]
    [InlineData("Sara", "12345", "secret123")]
    [InlineData("Sara", "01012345678", "123")]
    public void Register_InvalidData_IsRejected(string name, string phone, string password)
    {
        var result = Service().Register(name, phone, password);

        Assert.False(result.Success);
        Assert.Equal("VALIDATION_ERROR", result.Error);
        Assert.Empty(_repo.Customers);
    }
}