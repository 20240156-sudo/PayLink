using Microsoft.EntityFrameworkCore;
using PayLink.API.PaymentCore.Application.Idempotency;

namespace PayLink.API.PaymentCore.Infrastructure;

public sealed class EfIdempotencyStore : IIdempotencyStore
{
    private readonly PaymentDbContext _db;

    public EfIdempotencyStore(PaymentDbContext db)
    {
        _db = db;
    }

    public async Task<IdempotencyClaimResult> TryAcquireAsync(
        string key,
        string requestHash,
        CancellationToken cancellationToken = default)
    {
        var row = new IdempotencyRow
        {
            Key = key,
            RequestHash = requestHash,
            PaymentId = Guid.Empty,
            CreatedAt = DateTime.UtcNow,
            IsCompleted = false
        };

        _db.IdempotencyRecords.Add(row);

        try
        {
            await _db.SaveChangesAsync(cancellationToken);

            return new IdempotencyClaimResult(
                IdempotencyClaimStatus.Acquired);
        }
        catch (DbUpdateException)
        {
            _db.Entry(row).State = EntityState.Detached;

            var existing = await _db.IdempotencyRecords
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x => x.Key == key,
                    cancellationToken);

            if (existing is null)
                throw;

            var record = ToRecord(existing);

            if (!string.Equals(
                existing.RequestHash,
                requestHash,
                StringComparison.Ordinal))
            {
                return new IdempotencyClaimResult(
                    IdempotencyClaimStatus.Conflict,
                    record);
            }

            return existing.IsCompleted
                ? new IdempotencyClaimResult(
                    IdempotencyClaimStatus.Existing,
                    record)
                : new IdempotencyClaimResult(
                    IdempotencyClaimStatus.InProgress,
                    record);
        }
    }

    public async Task CompleteAsync(
        string key,
        IdempotencyRecord record,
        CancellationToken cancellationToken = default)
    {
        var row = await _db.IdempotencyRecords
            .FirstOrDefaultAsync(
                x => x.Key == key,
                cancellationToken);

        if (row is null)
        {
            throw new InvalidOperationException(
                "Idempotency key was not acquired.");
        }

        if (row.RequestHash != record.RequestHash ||
            !record.IsCompleted ||
            record.Key != key)
        {
            throw new InvalidOperationException(
                "Invalid idempotency completion.");
        }

        if (row.IsCompleted)
            return;

        row.PaymentId = record.PaymentId;
        row.ResponseStatusCode = record.ResponseStatusCode;
        row.ResponseBody = record.ResponseBody;
        row.IsCompleted = true;

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task AbandonAsync(
        string key,
        string requestHash,
        CancellationToken cancellationToken = default)
    {
        var row = await _db.IdempotencyRecords
            .FirstOrDefaultAsync(
                x => x.Key == key &&
                     x.RequestHash == requestHash &&
                     !x.IsCompleted,
                cancellationToken);

        if (row is null)
            return;

        _db.IdempotencyRecords.Remove(row);

        await _db.SaveChangesAsync(cancellationToken);
    }

    private static IdempotencyRecord ToRecord(
        IdempotencyRow row)
    {
        return new IdempotencyRecord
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
}
