namespace PayLink.Wallet.Application;

// FR-2: an admin upgrades a Basic customer to Verified (daily limit 5,000 -> 30,000 EGP)
public enum UpgradeStatus { Upgraded, AlreadyVerified, CustomerNotFound }

public record UpgradeResult(UpgradeStatus Status);

public interface ICustomerLevelStore
{
    // Basic -> Verified in ONE atomic update. True only when this call really changed the row.
    bool TryUpgradeToVerified(Guid customerId);

    bool CustomerExists(Guid customerId);
}

public class CustomerUpgradeService
{
    private readonly ICustomerLevelStore _store;
    public CustomerUpgradeService(ICustomerLevelStore store) => _store = store;

    public UpgradeResult UpgradeToVerified(Guid customerId)
    {
        if (_store.TryUpgradeToVerified(customerId))
            return new UpgradeResult(UpgradeStatus.Upgraded);

        // nothing changed: either already Verified (not an error) or no such customer
        return _store.CustomerExists(customerId)
            ? new UpgradeResult(UpgradeStatus.AlreadyVerified)
            : new UpgradeResult(UpgradeStatus.CustomerNotFound);
    }
}
