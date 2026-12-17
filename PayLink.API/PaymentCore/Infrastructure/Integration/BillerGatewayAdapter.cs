using PayLink.API.Billers;
using PayLink.API.PaymentCore.Application.Abstractions;

namespace PayLink.API.PaymentCore.Infrastructure.Integration;

/// <summary>Adapts Part C's real IBillerAdapter implementations to the stable Part-A gateway port.</summary>
public sealed class BillerGatewayAdapter(BillerAdapterFactory factory, PaymentBillerContextResolver resolver) : IBillerGateway
{
    public async Task ValidateAsync(string billerCode, IReadOnlyDictionary<string, string> parameters, CancellationToken cancellationToken = default)
    {
        var context = await resolver.ResolveAsync(billerCode, parameters, cancellationToken);
        _ = factory.For(context.Biller.Code);
    }

    public async Task<BillerPaymentResult> PayAsync(BillerPaymentRequest request, CancellationToken cancellationToken = default)
    {
        var context = await resolver.ResolveAsync(request.BillerCode, request.Parameters, cancellationToken);
        var adapter = factory.For(context.Biller.Code);
        var result = await adapter.PayAsync(new PayLink.API.Billers.BillerPaymentRequest(
            request.PaymentId.ToString("D"), context.SubscriberIdentifier, request.Amount), cancellationToken);
        return Map(result);
    }

    public async Task<BillerPaymentResult> CheckStatusAsync(string billerCode, string paymentReference, CancellationToken cancellationToken = default)
    {
        var adapter = factory.For(billerCode);
        var result = await adapter.CheckStatusAsync(paymentReference, cancellationToken);
        return Map(result);
    }

    private static BillerPaymentResult Map(BillerResult result) => result.Status switch
    {
        BillerResultStatus.Confirmed => new(BillerPaymentStatus.Completed, result.BillerReference, result.Reason),
        BillerResultStatus.Accepted => new(BillerPaymentStatus.Pending, result.BillerReference, result.Reason),
        BillerResultStatus.Refused => new(BillerPaymentStatus.Refused, result.BillerReference, result.Reason ?? result.ErrorCode),
        BillerResultStatus.Timeout => new(BillerPaymentStatus.Timeout, result.BillerReference, result.Reason),
        _ => new(BillerPaymentStatus.Timeout, result.BillerReference, "Unrecognized biller response.")
    };
}
