using PayLink.API.PaymentCore.Application.Contracts;
using PayLink.API.PaymentCore.Application.Validation;
using Xunit;

namespace PayLink.Tests.PaymentCore.Application.Validation;

public class CreatePaymentRequestValidatorTests
{
    [Fact]
    public void Validate_WithValidRequest_ShouldReturnNull()
    {
        var request = ValidRequest();

        var result = CreatePaymentRequestValidator.Validate(request);

        Assert.Null(result);
    }


    [Fact]
    public void Validate_WithMissingServiceId_ShouldReturnError()
    {
        var request = ValidRequest() with { ServiceId = Guid.Empty };

        var result = CreatePaymentRequestValidator.Validate(request);

        Assert.Equal("INVALID_SERVICE", result?.Code);
    }

    [Fact]
    public void Validate_WithInvalidAmount_ShouldReturnError()
    {
        var request = ValidRequest() with { Amount = 0m };

        var result = CreatePaymentRequestValidator.Validate(request);

        Assert.Equal("INVALID_AMOUNT", result?.Code);
    }

    [Fact]
    public void Validate_WithEmptyCustomerId_ShouldReturnError()
    {
        var request = ValidRequest() with { CustomerId = Guid.Empty };

        var result = CreatePaymentRequestValidator.Validate(request);

        Assert.Equal("INVALID_CUSTOMER", result?.Code);
    }

    [Fact]
    public void Validate_WithInvalidCurrency_ShouldReturnError()
    {
        var request = ValidRequest() with { Currency = "EG" };

        var result = CreatePaymentRequestValidator.Validate(request);

        Assert.Equal("INVALID_CURRENCY", result?.Code);
    }

    [Fact]
    public void Validate_WithEmptyCustomerContact_ShouldReturnError()
    {
        var request = ValidRequest() with { CustomerContact = "" };

        var result = CreatePaymentRequestValidator.Validate(request);

        Assert.Equal("INVALID_CUSTOMER_CONTACT", result?.Code);
    }
    [Fact]
    public void Validate_WithNullRequest_ShouldReturnError()
    {
        var result = CreatePaymentRequestValidator.Validate(null!);

        Assert.Equal("INVALID_REQUEST", result?.Code);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Validate_WithInvalidBillerCode_ShouldReturnError(string billerCode)
    {
        var request = ValidRequest() with { BillerCode = billerCode };

        var result = CreatePaymentRequestValidator.Validate(request);

        Assert.Equal("INVALID_BILLER", result?.Code);
    }

    [Fact]
    public void Validate_WithWhitespaceCustomerContact_ShouldReturnError()
    {
        var request = ValidRequest() with { CustomerContact = "   " };

        var result = CreatePaymentRequestValidator.Validate(request);

        Assert.Equal("INVALID_CUSTOMER_CONTACT", result?.Code);
    }

    [Theory]
    [InlineData("")]
    [InlineData("USDT")]
    public void Validate_WithInvalidCurrencyLength_ShouldReturnError(string currency)
    {
        var request = ValidRequest() with { Currency = currency };

        var result = CreatePaymentRequestValidator.Validate(request);

        Assert.Equal("INVALID_CURRENCY", result?.Code);
    }

    [Fact]
    public void Validate_WithNullBillerParameters_ShouldReturnError()
    {
        var request = ValidRequest() with { BillerParameters = null! };

        var result = CreatePaymentRequestValidator.Validate(request);

        Assert.Equal("INVALID_PARAMETERS", result?.Code);
    }

    private static CreatePaymentRequest ValidRequest()
    {
        return new CreatePaymentRequest(
            Guid.NewGuid(),
            "ELECTRICITY",
            200m,
            "EGP",
            new Dictionary<string, string>())
        {
            ServiceId = Guid.NewGuid(),
            CustomerContact = "test@example.com"
        };
    }
}
