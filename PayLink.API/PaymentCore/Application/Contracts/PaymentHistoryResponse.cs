
using PayLink.API.PaymentCore.Domain;

namespace PayLink.API.PaymentCore.Application.Contracts;

public sealed record PaymentHistoryResponse(
    string PaymentReference,
    Guid PaymentId,
    Guid CustomerId,
    Guid ServiceId,
    string BillerCode,
    string? BillerReference,
    decimal Amount,
    decimal FeeAmount,
    decimal TotalAmount,
    string Currency,
    PaymentStatus CurrentStatus,
    DateTime CreatedAt,
    IReadOnlyList<PaymentHistoryEntry> History);
