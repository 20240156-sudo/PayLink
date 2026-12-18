using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PayLink.Wallet.Application;
using PayLink.Wallet.Domain;
using PayLink.Wallet.Infrastructure;

namespace PayLink.Wallet.Tests;

// FR-2: Upgrade to Verified
public class CustomerUpgradeServiceTests
{
    private sealed class FakeLevelStore : ICustomerLevelStore
    {
        public readonly Dictionary<Guid, VerificationLevel> Levels = new();

        public bool TryUpgradeToVerified(Guid customerId)
        {
            if (!Levels.TryGetValue(customerId, out var level) || level != VerificationLevel.Basic) return false;
            Levels[customerId] = VerificationLevel.Verified;
            return true;
        }

        public bool CustomerExists(Guid customerId) => Levels.ContainsKey(customerId);
    }

    [Fact]
    public void BasicCustomer_BecomesVerified()
    {
        var store = new FakeLevelStore();
        var id = Guid.NewGuid();
        store.Levels[id] = VerificationLevel.Basic;

        var result = new CustomerUpgradeService(store).UpgradeToVerified(id);

        Assert.Equal(UpgradeStatus.Upgraded, result.Status);
        Assert.Equal(VerificationLevel.Verified, store.Levels[id]);
    }

    [Fact]
    public void AlreadyVerifiedCustomer_NothingChanges_AndNoError()
    {
        var store = new FakeLevelStore();
        var id = Guid.NewGuid();
        store.Levels[id] = VerificationLevel.Verified;

        var result = new CustomerUpgradeService(store).UpgradeToVerified(id);

        Assert.Equal(UpgradeStatus.AlreadyVerified, result.Status);
        Assert.Equal(VerificationLevel.Verified, store.Levels[id]);
    }

    [Fact]
    public void UpgradingTwice_IsUpgradedOnlyTheFirstTime()
    {
        var store = new FakeLevelStore();
        var id = Guid.NewGuid();
        store.Levels[id] = VerificationLevel.Basic;
        var service = new CustomerUpgradeService(store);

        Assert.Equal(UpgradeStatus.Upgraded, service.UpgradeToVerified(id).Status);
        Assert.Equal(UpgradeStatus.AlreadyVerified, service.UpgradeToVerified(id).Status);
    }

    [Fact]
    public void UnknownCustomer_IsReportedAsNotFound()
    {
        var result = new CustomerUpgradeService(new FakeLevelStore()).UpgradeToVerified(Guid.NewGuid());

        Assert.Equal(UpgradeStatus.CustomerNotFound, result.Status);
    }
}

public class CustomerUpgradeApiTests : IClassFixture<AdminApiFactory>
{
    private const string AdminKey = "test-admin-key";
    private readonly HttpClient _client;

    public CustomerUpgradeApiTests(AdminApiFactory factory) => _client = factory.CreateClient();

    private static string NewPhone() => "01" + Random.Shared.NextInt64(100_000_000, 999_999_999);

    private static WalletDbContext NewDb()
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Default")!;
        return new WalletDbContext(new DbContextOptionsBuilder<WalletDbContext>().UseNpgsql(connectionString).Options);
    }

    private async Task<Guid> RegisterCustomerAsync()
    {
        var response = await _client.PostAsJsonAsync("/api/auth/register",
            new { name = "Upgrade Test", phoneNumber = NewPhone(), password = "secret1" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("customerId").GetGuid();
    }

    private Task<HttpResponseMessage> UpgradeAsync(Guid customerId, string? key = AdminKey)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/admin/customers/{customerId}/upgrade");
        if (key is not null) request.Headers.Add("X-Admin-Key", key);
        return _client.SendAsync(request);
    }

    private static VerificationLevel LevelOf(Guid customerId)
    {
        using var db = NewDb();
        return new EfFraudAccountStore(db).Find(customerId)!.Level;
    }

    [CatalogDbFact]
    public async Task NewCustomer_IsBasic_AndAdminUpgradeMakesThemVerified()
    {
        var id = await RegisterCustomerAsync();
        Assert.Equal(VerificationLevel.Basic, LevelOf(id));

        var response = await UpgradeAsync(id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("Verified", doc.RootElement.GetProperty("level").GetString());
        Assert.True(doc.RootElement.GetProperty("changed").GetBoolean());
        Assert.Equal(VerificationLevel.Verified, LevelOf(id));
    }

    [CatalogDbFact]
    public async Task UpgradingAnAlreadyVerifiedCustomer_Returns200_AndChangesNothing()
    {
        var id = await RegisterCustomerAsync();
        await UpgradeAsync(id);

        var again = await UpgradeAsync(id);

        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        using var doc = JsonDocument.Parse(await again.Content.ReadAsStringAsync());
        Assert.False(doc.RootElement.GetProperty("changed").GetBoolean());
        Assert.Equal(VerificationLevel.Verified, LevelOf(id));

        // only the first call is written to the audit log
        var idText = id.ToString();
        using var db = NewDb();
        Assert.Equal(1, db.AuditLogs.Count(a =>
            a.Action == "CUSTOMER_UPGRADED_TO_VERIFIED" && a.EntityId == idText));
    }

    [CatalogDbFact]
    public async Task UpgradeWithoutAdminKey_Returns401_AndCustomerStaysBasic()
    {
        var id = await RegisterCustomerAsync();

        var response = await UpgradeAsync(id, key: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(VerificationLevel.Basic, LevelOf(id));
    }

    [CatalogDbFact]
    public async Task UpgradeWithWrongAdminKey_Returns403_AndCustomerStaysBasic()
    {
        var id = await RegisterCustomerAsync();

        var response = await UpgradeAsync(id, key: "wrong-key");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(VerificationLevel.Basic, LevelOf(id));
    }

    [CatalogDbFact]
    public async Task UpgradeOfUnknownCustomer_Returns404()
    {
        var response = await UpgradeAsync(Guid.NewGuid());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
