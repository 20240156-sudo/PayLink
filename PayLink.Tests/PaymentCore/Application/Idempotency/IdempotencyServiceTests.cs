
using PayLink.API.PaymentCore.Application.Idempotency;

namespace PayLink.Tests.PaymentCore.Application.Idempotency;

public class IdempotencyServiceTests
{
    private sealed class FakeIdempotencyStore : IIdempotencyStore
    {
        private readonly Dictionary<string, IdempotencyRecord> _records = new();

        public string? LastKey { get; private set; }
        public string? LastRequestHash { get; private set; }
        public IdempotencyRecord? LastCompletedRecord { get; private set; }
        public string? LastAbandonedKey { get; private set; }
        public string? LastAbandonedHash { get; private set; }

        public Task<IdempotencyClaimResult> TryAcquireAsync(
            string key,
            string requestHash,
            CancellationToken cancellationToken = default)
        {
            LastKey = key;
            LastRequestHash = requestHash;

            cancellationToken.ThrowIfCancellationRequested();

            if (_records.TryGetValue(key, out var existing))
            {
                if (existing.RequestHash != requestHash)
                    return Task.FromResult(
                        new IdempotencyClaimResult(IdempotencyClaimStatus.Conflict));

                return Task.FromResult(
                    new IdempotencyClaimResult(
                        existing.IsCompleted
                            ? IdempotencyClaimStatus.Existing
                            : IdempotencyClaimStatus.InProgress,
                        existing));
            }

            var record = new IdempotencyRecord
            {
                Key = key,
                RequestHash = requestHash,
                IsCompleted = false
            };

            _records.Add(key, record);

            return Task.FromResult(
                new IdempotencyClaimResult(
                    IdempotencyClaimStatus.Acquired,
                    record));
        }

        public Task CompleteAsync(
            string key,
            IdempotencyRecord record,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            LastKey = key;
            LastCompletedRecord = record;
            _records[key] = record;

            return Task.CompletedTask;
        }

        public Task AbandonAsync(
            string key,
            string requestHash,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            LastAbandonedKey = key;
            LastAbandonedHash = requestHash;
            _records.Remove(key);

            return Task.CompletedTask;
        }
    }

    private record CreatePaymentRequest(
        decimal Amount,
        string Currency,
        string BillerCode);

    [Fact]
    public async Task BeginAsync_WithNewKey_ShouldAcquireRequest()
    {
        var service = new IdempotencyService(new FakeIdempotencyStore());

        var request = new CreatePaymentRequest(200m, "EGP", "BILLER-01");

        var result = await service.BeginAsync("key-001", request);

        Assert.Equal(IdempotencyClaimStatus.Acquired, result.Status);
    }

    [Fact]
    public async Task BeginAsync_WithSameKeyAndSameRequest_ShouldReturnInProgress()
    {
        var store = new FakeIdempotencyStore();
        var service = new IdempotencyService(store);
        var request = new CreatePaymentRequest(200m, "EGP", "BILLER-01");

        await service.BeginAsync("key-001", request);

        var result = await service.BeginAsync("key-001", request);

        Assert.Equal(IdempotencyClaimStatus.InProgress, result.Status);
    }

    [Fact]
    public async Task BeginAsync_WithSameKeyAndDifferentRequest_ShouldReturnConflict()
    {
        var service = new IdempotencyService(new FakeIdempotencyStore());

        await service.BeginAsync(
            "key-001",
            new CreatePaymentRequest(200m, "EGP", "BILLER-01"));

        var result = await service.BeginAsync(
            "key-001",
            new CreatePaymentRequest(500m, "EGP", "BILLER-01"));

        Assert.Equal(IdempotencyClaimStatus.Conflict, result.Status);
    }

    [Fact]
    public async Task BeginAsync_WithEmptyKey_ShouldThrowException()
    {
        var service = new IdempotencyService(new FakeIdempotencyStore());

        await Assert.ThrowsAsync<ArgumentException>(
            () => service.BeginAsync(
                "",
                new CreatePaymentRequest(200m, "EGP", "BILLER-01")));
    }

    [Theory]
    [InlineData(" ")]
    [InlineData("   ")]
    [InlineData("\t")]
    public async Task BeginAsync_WithWhitespaceKey_ShouldThrowException(string key)
    {
        var service = new IdempotencyService(new FakeIdempotencyStore());

        await Assert.ThrowsAsync<ArgumentException>(
            () => service.BeginAsync(
                key,
                new CreatePaymentRequest(200m, "EGP", "BILLER-01")));
    }

    [Fact]
    public async Task BeginAsync_WithKeyLongerThan128Characters_ShouldThrowException()
    {
        var service = new IdempotencyService(new FakeIdempotencyStore());

        string key = new('a', 129);

        await Assert.ThrowsAsync<ArgumentException>(
            () => service.BeginAsync(
                key,
                new CreatePaymentRequest(200m, "EGP", "BILLER-01")));
    }

    [Fact]
    public async Task BeginAsync_With128CharacterKey_ShouldNotThrow()
    {
        var service = new IdempotencyService(new FakeIdempotencyStore());

        string key = new('a', 128);

        var result = await service.BeginAsync(
            key,
            new CreatePaymentRequest(200m, "EGP", "BILLER-01"));

        Assert.Equal(IdempotencyClaimStatus.Acquired, result.Status);
    }

    [Fact]
    public async Task BeginAsync_ShouldPassGeneratedFingerprintToStore()
    {
        var store = new FakeIdempotencyStore();
        var service = new IdempotencyService(store);
        var request = new CreatePaymentRequest(200m, "EGP", "BILLER-01");

        await service.BeginAsync("key-001", request);

        Assert.Equal("key-001", store.LastKey);
        Assert.Equal(RequestFingerprint.Create(request), store.LastRequestHash);
    }

    [Fact]
    public async Task BeginAsync_WithCancelledToken_ShouldPassCancellationToStore()
    {
        var service = new IdempotencyService(new FakeIdempotencyStore());

        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.BeginAsync(
                "key-001",
                new CreatePaymentRequest(200m, "EGP", "BILLER-01"),
                cts.Token));
    }

    [Fact]
    public async Task CompleteAsync_ShouldDelegateToStore()
    {
        var store = new FakeIdempotencyStore();
        var service = new IdempotencyService(store);

        var record = new IdempotencyRecord
        {
            Key = "key-001",
            RequestHash = "hash-001",
            PaymentId = Guid.NewGuid(),
            IsCompleted = true
        };

        await service.CompleteAsync("key-001", record);

        Assert.Equal("key-001", store.LastKey);
        Assert.Same(record, store.LastCompletedRecord);
    }

    [Fact]
    public async Task CompleteAsync_WithCancelledToken_ShouldPropagateCancellation()
    {
        var service = new IdempotencyService(new FakeIdempotencyStore());

        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        var record = new IdempotencyRecord
        {
            Key = "key-001",
            RequestHash = "hash-001",
            IsCompleted = true
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.CompleteAsync("key-001", record, cts.Token));
    }

    [Fact]
    public async Task AbandonAsync_ShouldDelegateToStoreWithRequestFingerprint()
    {
        var store = new FakeIdempotencyStore();
        var service = new IdempotencyService(store);
        var request = new CreatePaymentRequest(200m, "EGP", "BILLER-01");

        await service.AbandonAsync("key-001", request);

        Assert.Equal("key-001", store.LastAbandonedKey);
        Assert.Equal(RequestFingerprint.Create(request), store.LastAbandonedHash);
    }

    [Fact]
    public async Task AbandonAsync_WithCancelledToken_ShouldPropagateCancellation()
    {
        var service = new IdempotencyService(new FakeIdempotencyStore());

        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.AbandonAsync(
                "key-001",
                new CreatePaymentRequest(200m, "EGP", "BILLER-01"),
                cts.Token));
    }
}
