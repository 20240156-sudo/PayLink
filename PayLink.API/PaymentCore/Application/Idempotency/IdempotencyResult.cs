namespace PayLink.API.PaymentCore.Application.Idempotency;

public enum IdempotencyResultType
{
    NewRequest,
    ExistingRequest,
    Conflict
}

public record IdempotencyResult(
    IdempotencyResultType Type,
    IdempotencyRecord? Record = null);
