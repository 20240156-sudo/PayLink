using System.Collections.Concurrent;

namespace PayLink.API.PaymentCore.Application.Idempotency;

public sealed class InMemoryIdempotencyStore : IIdempotencyStore
{
    private readonly ConcurrentDictionary<string, IdempotencyRecord> _records =
        new(StringComparer.Ordinal);

    public Task<IdempotencyClaimResult> TryAcquireAsync(
        string key,
        string requestHash,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(key))
            throw new ArgumentException("Key is required.", nameof(key));

        if (string.IsNullOrWhiteSpace(requestHash))
            throw new ArgumentException(
                "Request hash is required.",
                nameof(requestHash));

        var pendingRecord = new IdempotencyRecord
        {
            Key = key,
            RequestHash = requestHash,
            PaymentId = Guid.Empty,
            IsCompleted = false
        };

        if (_records.TryAdd(key, pendingRecord))
        {
            return Task.FromResult(
                new IdempotencyClaimResult(
                    IdempotencyClaimStatus.Acquired));
        }

        if (!_records.TryGetValue(key, out var existingRecord))
        {
            return Task.FromResult(
                new IdempotencyClaimResult(
                    IdempotencyClaimStatus.InProgress));
        }

        if (!string.Equals(
            existingRecord.RequestHash,
            requestHash,
            StringComparison.Ordinal))
        {
            return Task.FromResult(
                new IdempotencyClaimResult(
                    IdempotencyClaimStatus.Conflict,
                    existingRecord));
        }

        if (existingRecord.IsCompleted)
        {
            return Task.FromResult(
                new IdempotencyClaimResult(
                    IdempotencyClaimStatus.Existing,
                    existingRecord));
        }

        return Task.FromResult(
            new IdempotencyClaimResult(
                IdempotencyClaimStatus.InProgress,
                existingRecord));
    }

    public Task CompleteAsync(
        string key,
        IdempotencyRecord record,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!_records.TryGetValue(key, out var existingRecord))
        {
            throw new InvalidOperationException(
                "Cannot complete an idempotency key that was not acquired.");
        }

        if (!string.Equals(
            existingRecord.RequestHash,
            record.RequestHash,
            StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Request hash does not match the acquired key.");
        }

        if (!string.Equals(key, record.Key, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Record key does not match the acquired key.");
        }

        if (!record.IsCompleted)
        {
            throw new InvalidOperationException(
                "Completed idempotency record must be marked as completed.");
        }

        if (!_records.TryUpdate(key, record, existingRecord))
        {
            throw new InvalidOperationException(
                "Idempotency record was modified concurrently.");
        }

        return Task.CompletedTask;
    }

    public Task AbandonAsync(
        string key,
        string requestHash,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (_records.TryGetValue(key, out var existingRecord) &&
            !existingRecord.IsCompleted &&
            string.Equals(
                existingRecord.RequestHash,
                requestHash,
                StringComparison.Ordinal))
        {
            var collection =
                (ICollection<KeyValuePair<string, IdempotencyRecord>>)_records;

            collection.Remove(
                new KeyValuePair<string, IdempotencyRecord>(
                    key,
                    existingRecord));
        }

        return Task.CompletedTask;
    }

}
