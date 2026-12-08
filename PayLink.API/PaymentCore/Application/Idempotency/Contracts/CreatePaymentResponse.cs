using PayLink.API.PaymentCore.Domain;

namespace PayLink.API.PaymentCore.Application.Contracts;

public record CreatePaymentResponse(
    Guid PaymentId,
    PaymentStatus Status,
    decimal Amount,
    string Currency
);
