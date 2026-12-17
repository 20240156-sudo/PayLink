namespace PayLink.Wallet.Contracts;

public record BillerInfo(Guid Id, string Code, string Name, string ProtocolType, bool IsActive);

public record BillerServiceInfo(
    Guid Id, Guid BillerId, string Name, string Category,
    bool SupportsInquiry, bool IsActive,
    decimal MinAmount, decimal MaxAmount,
    IReadOnlyList<string> RequiredFields);

public interface IBillerCatalog
{
    Task<BillerInfo?> GetBillerAsync(Guid billerId);
    Task<BillerInfo?> GetBillerByCodeAsync(string code, CancellationToken cancellationToken = default) => Task.FromResult<BillerInfo?>(null);
    Task<BillerServiceInfo?> GetServiceAsync(Guid serviceId);
    Task<IReadOnlyList<BillerServiceInfo>> GetServicesForBillerAsync(Guid billerId);
}