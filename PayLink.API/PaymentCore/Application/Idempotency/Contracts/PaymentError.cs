namespace PayLink.API.PaymentCore.Application.Contracts;

public record PaymentError(
    string Code,
    string Message
);
