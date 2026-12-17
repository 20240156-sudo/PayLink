namespace PayLink.API.PaymentCore.Application.Idempotency;

public interface IIdempotencyStore
{
    Task<IdempotencyClaimResult> TryAcquireAsync(
        string key,
        string requestHash,
        CancellationToken cancellationToken = default);

    Task CompleteAsync(
        string key,
        IdempotencyRecord record,
        CancellationToken cancellationToken = default);

    Task AbandonAsync(
        string key,
        string requestHash,
        CancellationToken cancellationToken = default)
    {
        return Task.CompletedTask;
    }
}
