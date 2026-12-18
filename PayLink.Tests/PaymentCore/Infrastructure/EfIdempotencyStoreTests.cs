using Microsoft.EntityFrameworkCore;
using PayLink.API.PaymentCore.Application.Idempotency;
using PayLink.API.PaymentCore.Infrastructure;

namespace PayLink.Tests.PaymentCore.Infrastructure;

public class EfIdempotencyStoreTests
{
    // Test 2: Concurrent requests with the same key in real PostgreSQL.
    [RequiresPaymentDatabaseFact]
    public async Task ConcurrentTryAcquire_WithSameKey_AllowsOnlyOneAcquired()
    {
        await PaymentCoreTestDb.EnsureMigratedAsync();

        var key = $"concurrent-{Guid.NewGuid():N}";
        const string hash = "hash-concurrent-001";
        using var startGate = new ManualResetEventSlim(false);

        async Task<IdempotencyClaimResult> AcquireAsync()
        {
            await Task.Yield();
            startGate.Wait();
            await using var db = PaymentCoreTestDb.NewContext();
            var store = new EfIdempotencyStore(db);
            return await store.TryAcquireAsync(key, hash);
        }

        var t1 = Task.Run(AcquireAsync);
        var t2 = Task.Run(AcquireAsync);

        startGate.Set();
        var results = await Task.WhenAll(t1, t2);

        Assert.Equal(1, results.Count(r => r.Status == IdempotencyClaimStatus.Acquired));
        Assert.Equal(
            1,
            results.Count(r =>
                r.Status is IdempotencyClaimStatus.InProgress or IdempotencyClaimStatus.Existing));

        await using var verifyDb = PaymentCoreTestDb.NewContext();
        var count = await verifyDb.IdempotencyRecords.CountAsync(x => x.Key == key);
        Assert.Equal(1, count);
    }

    [RequiresPaymentDatabaseFact]
    public async Task CompleteAsync_AndConflictCheck_PersistInPostgreSQL()
    {
        await PaymentCoreTestDb.EnsureMigratedAsync();

        var key = $"complete-{Guid.NewGuid():N}";
        const string hash = "hash-complete-001";
        var paymentId = Guid.NewGuid();

        await using (var db1 = PaymentCoreTestDb.NewContext())
        {
            var store1 = new EfIdempotencyStore(db1);
            var acquired = await store1.TryAcquireAsync(key, hash);
            Assert.Equal(IdempotencyClaimStatus.Acquired, acquired.Status);

            await store1.CompleteAsync(key, new IdempotencyRecord
            {
                Key = key,
                RequestHash = hash,
                PaymentId = paymentId,
                ResponseStatusCode = 200,
                ResponseBody = "{\"Succeeded\":true}",
                IsCompleted = true
            });
        }

        await using (var db2 = PaymentCoreTestDb.NewContext())
        {
            var store2 = new EfIdempotencyStore(db2);
            var replay = await store2.TryAcquireAsync(key, hash);
            Assert.Equal(IdempotencyClaimStatus.Existing, replay.Status);
            Assert.Equal(paymentId, replay.Record!.PaymentId);

            var conflict = await store2.TryAcquireAsync(key, "different-hash");
            Assert.Equal(IdempotencyClaimStatus.Conflict, conflict.Status);
        }
    }

    [RequiresPaymentDatabaseFact]
    public async Task AbandonAsync_RemovesPendingKey_SoItCanBeReacquired()
    {
        await PaymentCoreTestDb.EnsureMigratedAsync();

        var key = $"abandon-{Guid.NewGuid():N}";
        const string hash = "hash-abandon-001";

        await using (var db1 = PaymentCoreTestDb.NewContext())
        {
            var store = new EfIdempotencyStore(db1);
            var claim = await store.TryAcquireAsync(key, hash);
            Assert.Equal(IdempotencyClaimStatus.Acquired, claim.Status);

            await store.AbandonAsync(key, hash);
        }

        await using var db2 = PaymentCoreTestDb.NewContext();
        var reacquired = await new EfIdempotencyStore(db2).TryAcquireAsync(key, hash);
        Assert.Equal(IdempotencyClaimStatus.Acquired, reacquired.Status);
    }
}
