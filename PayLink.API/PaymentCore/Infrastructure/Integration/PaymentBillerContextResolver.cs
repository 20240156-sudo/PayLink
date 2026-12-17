using PayLink.Wallet.Contracts;

namespace PayLink.API.PaymentCore.Infrastructure.Integration;

public sealed record ResolvedBillerContext(BillerInfo Biller, BillerServiceInfo Service, string SubscriberIdentifier);

/// <summary>Resolves the real Biller Catalog records and validates the service-specific subscriber field.</summary>
public sealed class PaymentBillerContextResolver(IBillerCatalog catalog)
{
    public async Task<ResolvedBillerContext> ResolveAsync(
        string billerCode,
        IReadOnlyDictionary<string, string> parameters,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(billerCode))
            throw new InvalidOperationException("BILLER_CODE_REQUIRED");

        var biller = await catalog.GetBillerByCodeAsync(billerCode, cancellationToken)
            ?? throw new InvalidOperationException("BILLER_NOT_FOUND");
        if (!biller.IsActive)
            throw new InvalidOperationException("BILLER_INACTIVE");

        var services = await catalog.GetServicesForBillerAsync(biller.Id);
        var matches = services
            .Where(s => s.IsActive && s.RequiredFields.Count > 0 &&
                        s.RequiredFields.All(field => parameters.TryGetValue(field, out var value) && !string.IsNullOrWhiteSpace(value)))
            .ToArray();

        if (matches.Length == 0)
            throw new InvalidOperationException("BILLER_SERVICE_PARAMETERS_MISSING");
        if (matches.Length > 1)
            throw new InvalidOperationException("BILLER_SERVICE_AMBIGUOUS");

        var service = matches[0];
        if (service.RequiredFields.Count != 1)
            throw new InvalidOperationException("BILLER_ADAPTER_REQUIRES_ONE_SUBSCRIBER_FIELD");

        return new ResolvedBillerContext(biller, service, parameters[service.RequiredFields[0]]);
    }
}
