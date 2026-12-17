namespace PayLink.API.PaymentCore.Application.Idempotency;

public enum IdempotencyClaimStatus
{
    Acquired,
    Existing,
    InProgress,
    Conflict
}

public record IdempotencyClaimResult(
    IdempotencyClaimStatus Status,
    IdempotencyRecord? Record = null);