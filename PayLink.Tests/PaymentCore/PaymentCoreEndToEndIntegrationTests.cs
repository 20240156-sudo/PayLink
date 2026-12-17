using System.Net;
using System.Text;
using Microsoft.EntityFrameworkCore;
using PayLink.API.Billers;
using PayLink.API.Notifications;
using PayLink.API.PaymentCore.Application;
using PayLink.API.PaymentCore.Application.Idempotency;
using PayLink.API.PaymentCore.Infrastructure;
using PayLink.API.PaymentCore.Infrastructure.Integration;
using PayLink.Wallet.Application.Fees;
using PayLink.Wallet.Application.Fraud;
using PayLink.Wallet.Domain;
using PayLink.Wallet.Infrastructure;

namespace PayLink.Tests.PaymentCore;

public sealed class PostgresIntegrationFactAttribute : FactAttribute
{
    public PostgresIntegrationFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ConnectionStrings__Default")))
            Skip = "Set ConnectionStrings__Default to run the real PostgreSQL A-B-C integration tests.";
    }
}

[CollectionDefinition("PayLink PostgreSQL integration", DisableParallelization = true)]
public sealed class PayLinkPostgresIntegrationCollection { }

[Collection("PayLink PostgreSQL integration")]
public sealed class PaymentCoreEndToEndIntegrationTests
{
    [PostgresIntegrationFact]
    public async Task SuccessfulPayment_UsesRealWalletFraudFeesCatalogAndElectroCoAdapter()
    {
        var (db, customer, _) = await CreateCustomerWithWalletAsync(1_000m);
        await using (db)
        {
            var responseHandler = new StaticBillerHandler("""{"status":"PAID","transaction_id":"EC-TEST-1"}""");
            var orchestrator = BuildOrchestrator(db, responseHandler);

            var result = await orchestrator.CreatePaymentAsync(
                Request(customer.Id), "e2e-success-" + Guid.NewGuid().ToString("N"));

            Assert.True(result.Succeeded);
            Assert.Equal(PayLink.API.PaymentCore.Domain.PaymentStatus.Completed, result.Payment!.Status);
            Assert.Equal(1, responseHandler.CallCount);

            var wallets = new EfWalletRepository(db);
            var updated = wallets.FindByCustomerId(customer.Id)!;
            Assert.Equal(897.50m, updated.Available);
            Assert.Equal(0m, updated.Held);

            var platform = await db.Wallets.Include(w => w.Entries).SingleAsync(w => w.Id == PlatformWallet.Id);
            Assert.Contains(platform.Entries, e => e.EntryType == LedgerEntryType.FeeIncome && e.Amount == 2.50m);
        }
    }

    [PostgresIntegrationFact]
    public async Task FraudRejection_UsesActualFraudChain_BeforeWalletAndBiller()
    {
        var (db, customer, walletId) = await CreateCustomerWithWalletAsync(1_000m);
        await using (db)
        {
            var responseHandler = new StaticBillerHandler("""{"status":"PAID","transaction_id":"EC-SHOULD-NOT-CALL"}""");
            var orchestrator = BuildOrchestrator(db, responseHandler, new FraudOptions { MaxAmount = 50m });
            var result = await orchestrator.CreatePaymentAsync(Request(customer.Id), "e2e-fraud-" + Guid.NewGuid().ToString("N"));

            Assert.False(result.Succeeded);
            Assert.Equal("FRAUD_REJECTED", result.Error!.Code);
            Assert.Equal(0, responseHandler.CallCount);
            Assert.Equal(0, await db.LedgerEntries.CountAsync(e => e.WalletId == walletId && e.EntryType == LedgerEntryType.Hold));
        }
    }

    [PostgresIntegrationFact]
    public async Task InsufficientBalance_UsesActualWalletAndNeverCallsBiller()
    {
        var (db, customer, _) = await CreateCustomerWithWalletAsync(10m);
        await using (db)
        {
            var responseHandler = new StaticBillerHandler("""{"status":"PAID","transaction_id":"EC-SHOULD-NOT-CALL"}""");
            var orchestrator = BuildOrchestrator(db, responseHandler);
            var result = await orchestrator.CreatePaymentAsync(Request(customer.Id), "e2e-insufficient-" + Guid.NewGuid().ToString("N"));

            Assert.False(result.Succeeded);
            Assert.Equal(PayLink.API.PaymentCore.Domain.PaymentStatus.Rejected, result.Payment!.Status);
            Assert.Equal("INSUFFICIENT_FUNDS", result.Error!.Code);
            Assert.Equal(0, responseHandler.CallCount);
            var updated = new EfWalletRepository(db).FindByCustomerId(customer.Id)!;
            Assert.Equal(10m, updated.Available);
            Assert.Equal(0m, updated.Held);
        }
    }

    [PostgresIntegrationFact]
    public async Task PaymentAndIdempotencySurviveAContextRestart()
    {
        var (db, customer, _) = await CreateCustomerWithWalletAsync(1_000m);
        Guid paymentId;
        var key = "e2e-persist-" + Guid.NewGuid().ToString("N");
        var request = Request(customer.Id);
        await using (db)
        {
            var orchestrator = BuildOrchestrator(db, new StaticBillerHandler("""{"status":"PAID","transaction_id":"EC-PERSIST"}"""));
            var result = await orchestrator.CreatePaymentAsync(request, key);
            Assert.True(result.Succeeded);
            paymentId = result.Payment!.PaymentId;
        }

        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Default")!;
        var options = new DbContextOptionsBuilder<WalletDbContext>()
            .UseNpgsql(connectionString, x => x.MigrationsHistoryTable("__ef_migrations_wallet"))
            .Options;
        await using var restartedDb = new WalletDbContext(options);
        var store = new PaymentCorePostgresStore(restartedDb);
        var persisted = await store.GetByIdAsync(paymentId);
        var replayHandler = new StaticBillerHandler("""{"status":"PAID","transaction_id":"EC-MUST-NOT-REPLAY"}""");
        var replay = await BuildOrchestrator(restartedDb, replayHandler).CreatePaymentAsync(request, key);

        Assert.Equal(PayLink.API.PaymentCore.Domain.PaymentStatus.Completed, persisted!.Status);
        Assert.True(replay.IsReplay);
        Assert.Equal(paymentId, replay.Payment!.PaymentId);
        Assert.Equal(0, replayHandler.CallCount);
    }

    [PostgresIntegrationFact]
    public async Task PersistentIdempotency_ClaimsConcurrentDuplicateOnlyOnce_AndDetectsPayloadConflict()
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Default")!;
        var options = new DbContextOptionsBuilder<WalletDbContext>()
            .UseNpgsql(connectionString, x => x.MigrationsHistoryTable("__ef_migrations_wallet"))
            .Options;
        await using var firstDb = new WalletDbContext(options);
        await using var secondDb = new WalletDbContext(options);
        await firstDb.Database.MigrateAsync();
        await PaymentCoreSchema.EnsureCreatedAsync(firstDb);
        var firstStore = new PaymentCorePostgresStore(firstDb);
        var secondStore = new PaymentCorePostgresStore(secondDb);
        var key = "e2e-concurrent-" + Guid.NewGuid().ToString("N");

        var claims = await Task.WhenAll(
            firstStore.TryAcquireAsync(key, "same-payload"),
            secondStore.TryAcquireAsync(key, "same-payload"));
        var statuses = claims.Select(c => c.Status).ToArray();
        Assert.Contains(IdempotencyClaimStatus.Acquired, statuses);
        Assert.Contains(IdempotencyClaimStatus.InProgress, statuses);

        var conflict = await secondStore.TryAcquireAsync(key, "different-payload");
        Assert.Equal(IdempotencyClaimStatus.Conflict, conflict.Status);
    }

    [PostgresIntegrationFact]
    public async Task BillerRefusal_ReleasesActualWalletHold_AndPersistsRefundedStatus()
    {
        var (db, customer, _) = await CreateCustomerWithWalletAsync(1_000m);
        await using (db)
        {
            var responseHandler = new StaticBillerHandler("""{"status":"REFUSED","error_code":"EC-100","message":"Invalid meter"}""");
            var orchestrator = BuildOrchestrator(db, responseHandler);

            var result = await orchestrator.CreatePaymentAsync(
                Request(customer.Id), "e2e-refusal-" + Guid.NewGuid().ToString("N"));

            Assert.False(result.Succeeded);
            Assert.Equal(PayLink.API.PaymentCore.Domain.PaymentStatus.Refunded, result.Payment!.Status);
            Assert.Equal(1, responseHandler.CallCount);

            var updated = new EfWalletRepository(db).FindByCustomerId(customer.Id)!;
            Assert.Equal(1_000m, updated.Available);
            Assert.Equal(0m, updated.Held);
        }
    }

    private static async Task<(WalletDbContext Db, Customer Customer, Guid WalletId)> CreateCustomerWithWalletAsync(decimal balance)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Default")!;
        var options = new DbContextOptionsBuilder<WalletDbContext>()
            .UseNpgsql(connectionString, x => x.MigrationsHistoryTable("__ef_migrations_wallet"))
            .Options;
        var db = new WalletDbContext(options);
        await db.Database.MigrateAsync();
        await PaymentCoreSchema.EnsureCreatedAsync(db);

        var customer = new Customer
        {
            Name = "Integration Customer",
            PhoneNumber = "01" + Random.Shared.Next(100000000, 999999999).ToString(),
            PasswordHash = "integration-test-hash"
        };
        var wallet = new WalletAccount { CustomerId = customer.Id, OwnerType = WalletOwnerType.Customer };
        db.Customers.Add(customer);
        db.Wallets.Add(wallet);
        await db.SaveChangesAsync();
        wallet.TopUp(balance, "seed-" + Guid.NewGuid().ToString("N"));
        db.LedgerEntries.AddRange(wallet.Entries);
        await db.SaveChangesAsync();
        return (db, customer, wallet.Id);
    }

    private static PaymentOrchestrator BuildOrchestrator(WalletDbContext db, HttpMessageHandler billerHandler, FraudOptions? fraudOptions = null)
    {
        var catalog = new EfBillerCatalog(db);
        var resolver = new PaymentBillerContextResolver(catalog);

        var fraudService = new FraudService(
            catalog,
            new EfFraudAccountStore(db),
            new InMemoryVelocityTracker(),
            new InMemoryDailyLimitStore(),
            new SystemClock(),
            fraudOptions ?? new FraudOptions());
        var fraudAdapter = new FraudPaymentCheckerAdapter(fraudService, resolver);

        var feeOptions = new FeeOptions
        {
            Default = new FeeRuleOptions { Type = "Flat", Amount = 2.50m },
            Rules = [new FeeRuleOptions { Category = "Electricity", Type = "Flat", Amount = 2.50m }]
        };
        var feeCalculator = new PayLink.Wallet.Application.Fees.PaymentFeeCalculator(
            FeeEngineFactory.Create(feeOptions), catalog);
        var feeAdapter = new FeePaymentCalculatorAdapter(feeCalculator, resolver);

        var walletAdapter = new WalletPaymentGatewayAdapter(new EfWalletGateway(db, new WalletOptions()));
        var electroCo = new ElectroCoAdapter(
            new HttpClient(billerHandler) { BaseAddress = new Uri("http://electroco.integration/") },
            TimeSpan.FromSeconds(5), "integration-secret");
        var factory = new BillerAdapterFactory(new[] { electroCo });
        var billerAdapter = new BillerGatewayAdapter(factory, resolver);

        var store = new PaymentCorePostgresStore(db);
        return new PaymentOrchestrator(
            store,
            new IdempotencyService(store),
            fraudAdapter,
            feeAdapter,
            walletAdapter,
            billerAdapter,
            new NullPaymentEventPublisher());
    }

    private static PayLink.API.PaymentCore.Application.Contracts.CreatePaymentRequest Request(Guid customerId) =>
        new(customerId, "ELECTROCO", 100m, "EGP", new Dictionary<string, string> { ["meterNumber"] = "METER-E2E-1" })
        { CustomerContact = "+201000000000" };

    private sealed class StaticBillerHandler(string responseJson) : HttpMessageHandler
    {
        public int CallCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount++;
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.EndsWith("/v2/payments", request.RequestUri!.AbsolutePath);
            Assert.True(request.Headers.Contains("X-Signature"));
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(responseJson, Encoding.UTF8, "application/json")
            });
        }
    }

    private sealed class NullPaymentEventPublisher : IPaymentEventPublisher
    {
        public Task PublishAsync(PaymentFinished payment, CancellationToken ct = default) => Task.CompletedTask;
    }
}
