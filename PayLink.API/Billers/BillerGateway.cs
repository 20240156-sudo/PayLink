using PayLink.API.PaymentCore.Application.Abstractions;

using CoreBillerPaymentRequest =
    PayLink.API.PaymentCore.Application.Abstractions.BillerPaymentRequest;

namespace PayLink.API.Billers;

public sealed class BillerGateway : IBillerGateway
{
    private readonly BillerAdapterFactory _factory;

    public BillerGateway(BillerAdapterFactory factory)
    {
        _factory = factory;
    }

    public async Task<BillerPaymentResult> PayAsync(
        CoreBillerPaymentRequest request,
        CancellationToken cancellationToken = default)
    {
        var adapter = _factory.For(request.BillerCode);

        var subscriberIdentifier =
            ResolveSubscriberIdentifier(request.Parameters);

        var result = await adapter.PayAsync(
            new BillerPaymentRequest(
                request.PaymentId.ToString(),
                subscriberIdentifier,
                request.Amount),
            cancellationToken);

        return result.Status switch
        {
            BillerResultStatus.Confirmed =>
                new BillerPaymentResult(
                    BillerPaymentStatus.Completed,
                    result.BillerReference),

            BillerResultStatus.Accepted =>
                new BillerPaymentResult(
                    BillerPaymentStatus.Pending,
                    result.BillerReference),

            BillerResultStatus.Refused =>
                new BillerPaymentResult(
                    BillerPaymentStatus.Refused,
                    result.BillerReference,
                    result.Reason ?? result.ErrorCode),

            BillerResultStatus.Timeout =>
                new BillerPaymentResult(
                    BillerPaymentStatus.Timeout,
                    result.BillerReference,
                    result.Reason),

            _ => new BillerPaymentResult(
                BillerPaymentStatus.Timeout)
        };
    }

    private static string ResolveSubscriberIdentifier(
        IReadOnlyDictionary<string, string> parameters)
    {
        string[] preferredKeys =
        [
            "meterNumber",
            "meter_no",
            "phoneNumber",
            "phone",
            "subscriberIdentifier"
        ];

        foreach (var key in preferredKeys)
        {
            var match = parameters.FirstOrDefault(
                p => string.Equals(
                    p.Key,
                    key,
                    StringComparison.OrdinalIgnoreCase));

            if (!string.IsNullOrWhiteSpace(match.Value))
                return match.Value;
        }

        if (parameters.Count == 1)
        {
            var value = parameters.Values.First();

            if (!string.IsNullOrWhiteSpace(value))
                return value;
        }

        throw new ArgumentException(
            "A valid subscriber identifier is required.");
    }
}
