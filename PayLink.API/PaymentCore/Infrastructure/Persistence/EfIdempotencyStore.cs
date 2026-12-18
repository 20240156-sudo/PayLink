using Microsoft.EntityFrameworkCore;
using PayLink.API.PaymentCore.Application.Idempotency;

namespace PayLink.API.PaymentCore.Infrastructure.Persistence;

public sealed class EfIdempotencyStore(PaymentCoreDbContext db) : IIdempotencyStore
{
    public async Task<IdempotencyClaimResult> TryAcquireAsync(string key, string requestHash, CancellationToken cancellationToken = default)
    {
        db.IdempotencyRecords.Add(new IdempotencyRow
        {
            Key = key,
            RequestHash = requestHash,
            CreatedAt = DateTime.UtcNow,
            IsCompleted = false,
            PaymentId = Guid.Empty
        });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return new IdempotencyClaimResult(IdempotencyClaimStatus.Acquired);
        }
        catch (DbUpdateException)
        {
            var failed = db.ChangeTracker.Entries<IdempotencyRow>().FirstOrDefault(x => x.Entity.Key == key);
            if (failed is not null) failed.State = EntityState.Detached;
        }

        var existing = await db.IdempotencyRecords.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Key == key, cancellationToken);
        if (existing is null)
            return new IdempotencyClaimResult(IdempotencyClaimStatus.InProgress);

        // Recover a key abandoned by a process crash before the payment was completed.
        // The compare-and-delete condition prevents deleting a newer concurrent claim.
        if (!existing.IsCompleted && existing.CreatedAt < DateTime.UtcNow.AddMinutes(-10))
        {
            await db.IdempotencyRecords
                .Where(x => x.Key == key && !x.IsCompleted && x.CreatedAt == existing.CreatedAt)
                .ExecuteDeleteAsync(cancellationToken);
            return await TryAcquireAsync(key, requestHash, cancellationToken);
        }

        var record = ToRecord(existing);
        if (!string.Equals(existing.RequestHash, requestHash, StringComparison.Ordinal))
            return new IdempotencyClaimResult(IdempotencyClaimStatus.Conflict, record);
        return existing.IsCompleted
            ? new IdempotencyClaimResult(IdempotencyClaimStatus.Existing, record)
            : new IdempotencyClaimResult(IdempotencyClaimStatus.InProgress, record);
    }

    public async Task CompleteAsync(string key, IdempotencyRecord record, CancellationToken cancellationToken = default)
    {
        var updated = await db.IdempotencyRecords
            .Where(x => x.Key == key && x.RequestHash == record.RequestHash && !x.IsCompleted)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.PaymentId, record.PaymentId)
                .SetProperty(x => x.ResponseStatusCode, record.ResponseStatusCode)
                .SetProperty(x => x.ResponseBody, record.ResponseBody)
                .SetProperty(x => x.IsCompleted, true), cancellationToken);
        if (updated != 1)
            throw new InvalidOperationException("Idempotency record was not acquired or was already completed.");
    }

    public async Task AbandonAsync(string key, string requestHash, CancellationToken cancellationToken = default)
    {
        await db.IdempotencyRecords
            .Where(x => x.Key == key && x.RequestHash == requestHash && !x.IsCompleted)
            .ExecuteDeleteAsync(cancellationToken);
    }

    private static IdempotencyRecord ToRecord(IdempotencyRow row) => new()
    {
        Key = row.Key,
        RequestHash = row.RequestHash,
        PaymentId = row.PaymentId,
        ResponseStatusCode = row.ResponseStatusCode,
        ResponseBody = row.ResponseBody,
        IsCompleted = row.IsCompleted,
        CreatedAt = row.CreatedAt
    };
}
