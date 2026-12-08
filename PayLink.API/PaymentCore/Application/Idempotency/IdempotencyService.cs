
namespace PayLink.API.PaymentCore.Application.Idempotency;

public class IdempotencyService
{
    private readonly IIdempotencyStore _store;

    public IdempotencyService(IIdempotencyStore store)
    {
        _store = store;
    }

    public async Task<IdempotencyClaimResult> BeginAsync(
        string key,
        object request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(key))
            throw new ArgumentException(
                "Idempotency key is required.",
                nameof(key));

        if (key.Length > 128)
            throw new ArgumentException(
                "Idempotency key cannot exceed 128 characters.",
                nameof(key));

        string requestHash = RequestFingerprint.Create(request);

        return await _store.TryAcquireAsync(
            key,
            requestHash,
            cancellationToken);
    }

    public Task CompleteAsync(
        string key,
        IdempotencyRecord record,
        CancellationToken cancellationToken = default)
    {
        return _store.CompleteAsync(
            key,
            record,
            cancellationToken);
    }

    public Task AbandonAsync(
        string key,
        object request,
        CancellationToken cancellationToken = default)
    {
        string requestHash = RequestFingerprint.Create(request);

        return _store.AbandonAsync(
            key,
            requestHash,
            cancellationToken);
    }
}
