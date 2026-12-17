using Microsoft.EntityFrameworkCore;
using PayLink.Wallet.Application;
using PayLink.Wallet.Application.Fraud;
using PayLink.Wallet.Domain;
using PayLink.Wallet.Infrastructure;

namespace PayLink.Wallet.Tests;

public class EfRepositoriesTests
{
    private static WalletDbContext NewDb()
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Default")!;
        var options = new DbContextOptionsBuilder<WalletDbContext>().UseNpgsql(connectionString).Options;
        return new WalletDbContext(options);
    }

    private static string NewPhone() => "01" + Random.Shared.NextInt64(100_000_000, 999_999_999);

    private static (Customer customer, WalletAccount wallet) NewCustomerWithWallet()
    {
        var customer = new Customer { Name = "Test Customer", PhoneNumber = NewPhone(), PasswordHash = "hash-value" };
        var wallet = new WalletAccount { OwnerType = WalletOwnerType.Customer, CustomerId = customer.Id };
        return (customer, wallet);
    }

    [RequiresDatabaseFact]
    public void Registration_SavesCustomer_AndLoginCanFindThePhone()
    {
        var (customer, wallet) = NewCustomerWithWallet();

        using (var db = NewDb())
        {
            var customers = new EfCustomerRepository(db);
            Assert.False(customers.PhoneExists(customer.PhoneNumber));
            customers.Add(customer, wallet);
        }

        using (var db = NewDb())
        {
            Assert.True(new EfCustomerRepository(db).PhoneExists(customer.PhoneNumber));

            var account = new EfAccountRepository(db).FindByPhone(customer.PhoneNumber);
            Assert.NotNull(account);
            Assert.Equal(customer.Id, account!.Id);
            Assert.Equal("Customer", account.Role);
            Assert.Equal("hash-value", account.PasswordHash);
        }
    }

    [RequiresDatabaseFact]
    public void TopUp_IsSavedInTheLedger_AndSurvivesReloading()
    {
        var (customer, wallet) = NewCustomerWithWallet();
        using (var db = NewDb())
            new EfCustomerRepository(db).Add(customer, wallet);

        using (var db = NewDb())
        {
            var repo = new EfWalletRepository(db);
            var loaded = repo.FindByCustomerId(customer.Id)!;
            loaded.TopUp(150m, "topup-" + Guid.NewGuid());
            repo.Save(loaded);
        }

        using (var db = NewDb())
        {
            var reloaded = new EfWalletRepository(db).FindByCustomerId(customer.Id)!;
            Assert.Equal(150m, reloaded.Available);
            Assert.Single(reloaded.Entries);
        }
    }

    [RequiresDatabaseFact]
    public void BlockTemporarily_ChangesStatusAndBlockedUntil()
    {
        var (customer, wallet) = NewCustomerWithWallet();
        using (var db = NewDb())
            new EfCustomerRepository(db).Add(customer, wallet);

        using (var db = NewDb())
        {
            var store = new EfFraudAccountStore(db);
            Assert.Equal(AccountStatus.Active, store.Find(customer.Id)!.Status);
            store.BlockTemporarily(customer.Id, DateTime.UtcNow.AddMinutes(10));
        }

        using (var db = NewDb())
        {
            var account = new EfFraudAccountStore(db).Find(customer.Id)!;
            Assert.Equal(AccountStatus.TemporarilyBlocked, account.Status);
            Assert.NotNull(account.BlockedUntil);
        }
    }

    [RequiresDatabaseFact]
    public async Task Catalog_ReturnsTheSeededElectricityService()
    {
        using var db = NewDb();
        var catalog = new EfBillerCatalog(db);

        var biller = await catalog.GetBillerAsync(CatalogSeedIds.ElectroCo);
        Assert.Equal("ELECTROCO", biller!.Code);

        var services = await catalog.GetServicesForBillerAsync(CatalogSeedIds.ElectroCo);
        var service = Assert.Single(services);
        Assert.Equal("Electricity", service.Category);
        Assert.Equal(5m, service.MinAmount);
        Assert.Contains("meterNumber", service.RequiredFields);

        Assert.Null(await catalog.GetServiceAsync(Guid.NewGuid()));
    }
}