using PayLink.API.PaymentCore.Application.Contracts;

namespace PayLink.API.PaymentCore.Application.Validation;

public static class CreatePaymentRequestValidator
{
    public static PaymentError? Validate(CreatePaymentRequest request)
    {
        if (request is null)
            return new("INVALID_REQUEST", "Request is required.");

        if (request.CustomerId == Guid.Empty)
            return new("INVALID_CUSTOMER", "Customer ID is required.");
        if (string.IsNullOrWhiteSpace(request.CustomerContact))
            return new("INVALID_CUSTOMER_CONTACT", "Customer contact is required.");

        if (string.IsNullOrWhiteSpace(request.BillerCode))
            return new("INVALID_BILLER", "Biller code is required.");

        if (request.ServiceId == Guid.Empty)
            return new("INVALID_SERVICE", "Service ID is required.");

        if (request.Amount <= 0)
            return new("INVALID_AMOUNT", "Amount must be greater than zero.");

        if (string.IsNullOrWhiteSpace(request.Currency) ||
            request.Currency.Length != 3)
            return new("INVALID_CURRENCY", "Currency must be a 3-letter code.");

        if (request.BillerParameters is null)
            return new("INVALID_PARAMETERS", "Biller parameters are required.");

        return null;
    }
}
