using Microsoft.Extensions.DependencyInjection;
using PayLink.API.PaymentCore.Domain;
using PayLink.API.PaymentCore.Infrastructure;
using PayLink.API.Reconciliation;

namespace PayLink.Tests.PaymentCore.Infrastructure;

public class EfPaymentRepositoryTests
{
    // Test 1: Persistence after restart (separate DbContext instances) including full payment context.
    [RequiresPaymentDatabaseFact]
    public async Task SavedPayment_PersistsAllContextFieldsAcrossDbContextRestarts()
    {
        await PaymentCoreTestDb.EnsureMigratedAsync();

        var customerId = Guid.NewGuid();
        var billerId = Guid.NewGuid();
        var serviceId = Guid.NewGuid();
        var agentId = Guid.NewGuid();

        var payment = new Payment(
            275.50m,
            "EGP",
            customerId,
            billerId,
            serviceId,
            agentId,
            "TOPUPNET",
            4.50m,
            "customer@example.com");

        payment.TransitionTo(PaymentStatus.FundsHeld);
        payment.TransitionTo(PaymentStatus.SentToBiller);
        payment.SetBillerReference("TN-PERSIST-1");
        payment.TransitionTo(PaymentStatus.Completed);

        await using (var writeDb = PaymentCoreTestDb.NewContext())
        {
            var repo = new EfPaymentRepository(writeDb);
            await repo.AddAsync(payment);
        }

        await using var readDb = PaymentCoreTestDb.NewContext();
        var readRepo = new EfPaymentRepository(readDb);
        var loaded = await readRepo.GetByIdAsync(payment.Id);

        Assert.NotNull(loaded);
        Assert.Equal(payment.Id, loaded!.Id);
        Assert.Equal(275.50m, loaded.Amount);
        Assert.Equal("EGP", loaded.Currency);
        Assert.Equal(PaymentStatus.Completed, loaded.Status);
        Assert.Equal(customerId, loaded.CustomerId);
        Assert.Equal(billerId, loaded.BillerId);
        Assert.Equal(serviceId, loaded.ServiceId);
        Assert.Equal(agentId, loaded.AgentId);
        Assert.Equal("TOPUPNET", loaded.BillerCode);
        Assert.Equal(4.50m, loaded.FeeAmount);
        Assert.Equal("customer@example.com", loaded.CustomerContact);
        Assert.Equal("TN-PERSIST-1", loaded.BillerReference);
        Assert.Null(loaded.FailureReason);
    }

    [RequiresPaymentDatabaseFact]
    public async Task EfPaymentRecordSource_ReturnsPersistedPaymentsForBillerAndDay()
    {
        await PaymentCoreTestDb.EnsureMigratedAsync();

        var uniqueBiller = $"BILLER_{Guid.NewGuid():N}"[..20];
        var payment = new Payment(
            180m,
            "EGP",
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            null,
            uniqueBiller,
            2.50m,
            "recon@example.com");

        payment.TransitionTo(PaymentStatus.FundsHeld);
        payment.TransitionTo(PaymentStatus.SentToBiller);
        payment.TransitionTo(PaymentStatus.Completed);

        await using (var db = PaymentCoreTestDb.NewContext())
        {
            await new EfPaymentRepository(db).AddAsync(payment);
        }

        var services = new ServiceCollection();
        services.AddScoped(_ => PaymentCoreTestDb.NewContext());
        await using var provider = services.BuildServiceProvider();

        var source = new EfPaymentRecordSource(
            provider.GetRequiredService<IServiceScopeFactory>());

        var day = DateOnly.FromDateTime(payment.CreatedAt);
        var records = await source.GetAsync(uniqueBiller, day);

        var record = Assert.Single(records);
        Assert.Equal(payment.Id.ToString(), record.Reference);
        Assert.Equal(180m, record.Amount);
        Assert.Equal(RecordStatus.Completed, record.Status);
    }

    [RequiresPaymentDatabaseFact]
    public async Task UpdateAsync_PersistsStatusTransitionAcrossDbContexts()
    {
        await PaymentCoreTestDb.EnsureMigratedAsync();

        var payment = new Payment(150m, "EGP");

        await using (var db1 = PaymentCoreTestDb.NewContext())
        {
            await new EfPaymentRepository(db1).AddAsync(payment);
        }

        payment.TransitionTo(PaymentStatus.FundsHeld);
        payment.TransitionTo(PaymentStatus.SentToBiller);
        payment.TransitionTo(PaymentStatus.Failed);
        payment.TransitionTo(PaymentStatus.Refunded);

        await using (var db2 = PaymentCoreTestDb.NewContext())
        {
            await new EfPaymentRepository(db2).UpdateAsync(payment);
        }

        await using var db3 = PaymentCoreTestDb.NewContext();
        var reloaded = await new EfPaymentRepository(db3).GetByIdAsync(payment.Id);

        Assert.NotNull(reloaded);
        Assert.Equal(PaymentStatus.Refunded, reloaded!.Status);
        Assert.Equal(150m, reloaded.Amount);
    }
}
