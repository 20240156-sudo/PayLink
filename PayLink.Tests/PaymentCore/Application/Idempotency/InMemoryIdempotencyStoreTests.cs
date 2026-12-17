
using PayLink.API.PaymentCore.Application.Idempotency;

namespace PayLink.Tests.PaymentCore.Application.Idempotency;

public class InMemoryIdempotencyStoreTests
{
    private readonly InMemoryIdempotencyStore _store = new();

    private static IdempotencyRecord CompletedRecord(
        string key = "key-001",
        string hash = "hash-001")
    {
        return new IdempotencyRecord
        {
            Key = key,
            RequestHash = hash,
            PaymentId = Guid.NewGuid(),
            ResponseStatusCode = 200,
            ResponseBody = "Success",
            IsCompleted = true
        };
    }

    [Fact]
    public async Task TryAcquireAsync_WithNewKey_ShouldAcquire()
    {
        var result = await _store.TryAcquireAsync("key-001", "hash-001");

        Assert.Equal(IdempotencyClaimStatus.Acquired, result.Status);
        Assert.Null(result.Record);
    }

    [Fact]
    public async Task TryAcquireAsync_WithSameKeyAndHashWhilePending_ShouldReturnInProgress()
    {
        await _store.TryAcquireAsync("key-001", "hash-001");

        var result = await _store.TryAcquireAsync("key-001", "hash-001");

        Assert.Equal(IdempotencyClaimStatus.InProgress, result.Status);
        Assert.NotNull(result.Record);
        Assert.Equal("key-001", result.Record.Key);
    }

    [Fact]
    public async Task TryAcquireAsync_WithDifferentHash_ShouldReturnConflict()
    {
        await _store.TryAcquireAsync("key-001", "hash-001");

        var result = await _store.TryAcquireAsync("key-001", "hash-002");

        Assert.Equal(IdempotencyClaimStatus.Conflict, result.Status);
        Assert.NotNull(result.Record);
    }

    [Fact]
    public async Task TryAcquireAsync_AfterCompletion_ShouldReturnExisting()
    {
        await _store.TryAcquireAsync("key-001", "hash-001");

        var record = CompletedRecord();
        await _store.CompleteAsync("key-001", record);

        var result = await _store.TryAcquireAsync("key-001", "hash-001");

        Assert.Equal(IdempotencyClaimStatus.Existing, result.Status);
        Assert.Same(record, result.Record);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public async Task TryAcquireAsync_WithInvalidKey_ShouldThrow(string key)
    {
        await Assert.ThrowsAsync<ArgumentException>(
            () => _store.TryAcquireAsync(key, "hash-001"));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public async Task TryAcquireAsync_WithInvalidHash_ShouldThrow(string hash)
    {
        await Assert.ThrowsAsync<ArgumentException>(
            () => _store.TryAcquireAsync("key-001", hash));
    }

    [Fact]
    public async Task TryAcquireAsync_WithCancelledToken_ShouldThrow()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _store.TryAcquireAsync("key-001", "hash-001", cts.Token));
    }

    [Fact]
    public async Task CompleteAsync_WithoutAcquiredKey_ShouldThrow()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _store.CompleteAsync("missing", CompletedRecord("missing")));
    }

    [Fact]
    public async Task CompleteAsync_WithDifferentHash_ShouldThrow()
    {
        await _store.TryAcquireAsync("key-001", "hash-001");

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _store.CompleteAsync(
                "key-001",
                CompletedRecord("key-001", "different-hash")));
    }

    [Fact]
    public async Task CompleteAsync_WithDifferentKey_ShouldThrow()
    {
        await _store.TryAcquireAsync("key-001", "hash-001");

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _store.CompleteAsync(
                "key-001",
                CompletedRecord("another-key", "hash-001")));
    }

    [Fact]
    public async Task CompleteAsync_WithIncompleteRecord_ShouldThrow()
    {
        await _store.TryAcquireAsync("key-001", "hash-001");

        var record = new IdempotencyRecord
        {
            Key = "key-001",
            RequestHash = "hash-001",
            IsCompleted = false
        };

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _store.CompleteAsync("key-001", record));
    }

    [Fact]
    public async Task CompleteAsync_WithValidRecord_ShouldSaveCompletedRecord()
    {
        await _store.TryAcquireAsync("key-001", "hash-001");
        var record = CompletedRecord();

        await _store.CompleteAsync("key-001", record);

        var result = await _store.TryAcquireAsync("key-001", "hash-001");

        Assert.Equal(IdempotencyClaimStatus.Existing, result.Status);
        Assert.Same(record, result.Record);
    }

    [Fact]
    public async Task CompleteAsync_WithCancelledToken_ShouldThrow()
    {
        await _store.TryAcquireAsync("key-001", "hash-001");

        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _store.CompleteAsync(
                "key-001", CompletedRecord(), cts.Token));
    }

    [Fact]
    public async Task AbandonAsync_WithMatchingPendingRequest_ShouldReleaseKey()
    {
        await _store.TryAcquireAsync("key-001", "hash-001");

        await _store.AbandonAsync("key-001", "hash-001");

        var result = await _store.TryAcquireAsync("key-001", "hash-001");

        Assert.Equal(IdempotencyClaimStatus.Acquired, result.Status);
    }

    [Fact]
    public async Task AbandonAsync_WithDifferentHash_ShouldKeepRecord()
    {
        await _store.TryAcquireAsync("key-001", "hash-001");

        await _store.AbandonAsync("key-001", "wrong-hash");

        var result = await _store.TryAcquireAsync("key-001", "hash-001");

        Assert.Equal(IdempotencyClaimStatus.InProgress, result.Status);
    }

    [Fact]
    public async Task AbandonAsync_WithCompletedRecord_ShouldKeepRecord()
    {
        await _store.TryAcquireAsync("key-001", "hash-001");
        await _store.CompleteAsync("key-001", CompletedRecord());

        await _store.AbandonAsync("key-001", "hash-001");

        var result = await _store.TryAcquireAsync("key-001", "hash-001");

        Assert.Equal(IdempotencyClaimStatus.Existing, result.Status);
    }

    [Fact]
    public async Task AbandonAsync_WithUnknownKey_ShouldNotThrow()
    {
        await _store.AbandonAsync("missing", "hash-001");
    }

    [Fact]
    public async Task AbandonAsync_WithCancelledToken_ShouldThrow()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _store.AbandonAsync(
                "key-001", "hash-001", cts.Token));
    }
}
