
namespace PayLink.API.PaymentCore.Domain;

public sealed record PaymentHistoryEntry(
    Guid PaymentId,
    PaymentStatus? FromStatus,
    PaymentStatus ToStatus,
    DateTime ChangedAt,
    string ChangedBy,
    string? Reason);
