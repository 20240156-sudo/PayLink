using Microsoft.Extensions.DependencyInjection;
using PayLink.API.Billers;
using PayLink.API.PaymentCore.Application.Abstractions;

namespace PayLink.API.PaymentCore.Infrastructure;

public sealed class RepositoryPaymentLookup : IPaymentLookup
{
    private readonly IServiceScopeFactory _scopeFactory;

    public RepositoryPaymentLookup(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
    }

    public async Task<bool> ExistsAsync(
        string paymentReference,
        CancellationToken ct = default)
    {
        if (!Guid.TryParse(paymentReference, out var paymentId))
            return false;

        await using var scope = _scopeFactory.CreateAsyncScope();
        var repository = scope.ServiceProvider
            .GetRequiredService<IPaymentRepository>();

        var payment = await repository.GetByIdAsync(paymentId, ct);
        return payment is not null;
    }
}
