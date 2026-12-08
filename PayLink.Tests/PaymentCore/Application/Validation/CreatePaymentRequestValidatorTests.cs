using PayLink.API.PaymentCore.Application.Contracts;
using PayLink.API.PaymentCore.Application.Validation;

namespace PayLink.Tests.PaymentCore.Application.Validation;

public class CreatePaymentRequestValidatorTests
{
    [Fact]
    public void Validate_WithValidRequest_ShouldReturnNull()
    {
        var request = new CreatePaymentRequest(
            Guid.NewGuid(),
            "ELECTRICITY",
            200m,
            "EGP",
            new Dictionary<string, string>());

        var result = CreatePaymentRequestValidator.Validate(request);

        Assert.Null(result);
    }

    [Fact]
    public void Validate_WithInvalidAmount_ShouldReturnError()
    {
        var request = new CreatePaymentRequest(
            Guid.NewGuid(),
            "ELECTRICITY",
            0m,
            "EGP",
            new Dictionary<string, string>());

        var result = CreatePaymentRequestValidator.Validate(request);

        Assert.Equal("INVALID_AMOUNT", result?.Code);
    }

    [Fact]
    public void Validate_WithEmptyCustomerId_ShouldReturnError()
    {
        var request = new CreatePaymentRequest(
            Guid.Empty,
            "ELECTRICITY",
            200m,
            "EGP",
            new Dictionary<string, string>());

        var result = CreatePaymentRequestValidator.Validate(request);

        Assert.Equal("INVALID_CUSTOMER", result?.Code);
    }

    [Fact]
    public void Validate_WithInvalidCurrency_ShouldReturnError()
    {
        var request = new CreatePaymentRequest(
            Guid.NewGuid(),
            "ELECTRICITY",
            200m,
            "EG",
            new Dictionary<string, string>());

        var result = CreatePaymentRequestValidator.Validate(request);

        Assert.Equal("INVALID_CURRENCY", result?.Code);
    }
}
