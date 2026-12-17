namespace PayLink.API.PaymentCore.Application.Idempotency;

public class IdempotencyRecord
{
    public string Key { get; init; } = string.Empty;

    public string RequestHash { get; init; } = string.Empty;

    public Guid PaymentId { get; init; }

    public int ResponseStatusCode { get; init; }

    public string ResponseBody { get; init; } = string.Empty;

    public bool IsCompleted { get; init; }

    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;
}