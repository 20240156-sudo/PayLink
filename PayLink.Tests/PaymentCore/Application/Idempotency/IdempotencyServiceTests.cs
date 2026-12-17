using PayLink.API.PaymentCore.Application.Idempotency;

namespace PayLink.Tests.PaymentCore.Application.Idempotency;

public class IdempotencyServiceTests
{
    private sealed class FakeIdempotencyStore : IIdempotencyStore
    {
        private readonly Dictionary<string, IdempotencyRecord> _records = new();

        public Task<IdempotencyClaimResult> TryAcquireAsync(
            string key,
            string requestHash,
            CancellationToken cancellationToken = default)
        {
            if (_records.TryGetValue(key, out var existing))
            {
                if (existing.RequestHash != requestHash)
                {
                    return Task.FromResult(
                        new IdempotencyClaimResult(
                            IdempotencyClaimStatus.Conflict));
                }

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
            _records[key] = record;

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
        var service = new IdempotencyService(
            new FakeIdempotencyStore());

        var request = new CreatePaymentRequest(
            200m, "EGP", "BILLER-01");

        var result = await service.BeginAsync("key-001", request);

        Assert.Equal(IdempotencyClaimStatus.Acquired, result.Status);
    }

    [Fact]
    public async Task BeginAsync_WithSameKeyAndSameRequest_ShouldReturnExisting()
    {
        var store = new FakeIdempotencyStore();
        var service = new IdempotencyService(store);

        var request = new CreatePaymentRequest(
            200m, "EGP", "BILLER-01");

        await service.BeginAsync("key-001", request);

        var result = await service.BeginAsync("key-001", request);

        Assert.Equal(IdempotencyClaimStatus.InProgress, result.Status);
    }

    [Fact]
    public async Task BeginAsync_WithSameKeyAndDifferentRequest_ShouldReturnConflict()
    {
        var service = new IdempotencyService(
            new FakeIdempotencyStore());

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
        var service = new IdempotencyService(
            new FakeIdempotencyStore());

        var request = new CreatePaymentRequest(
            200m, "EGP", "BILLER-01");

        await Assert.ThrowsAsync<ArgumentException>(
            () => service.BeginAsync("", request));
    }

    [Fact]
    public async Task BeginAsync_WithKeyLongerThan128Characters_ShouldThrowException()
    {
        var service = new IdempotencyService(
            new FakeIdempotencyStore());

        var request = new CreatePaymentRequest(
            200m, "EGP", "BILLER-01");

        string key = new('a', 129);

        await Assert.ThrowsAsync<ArgumentException>(
            () => service.BeginAsync(key, request));
    }
}
