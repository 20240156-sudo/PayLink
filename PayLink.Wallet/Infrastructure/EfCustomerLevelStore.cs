using Microsoft.EntityFrameworkCore;
using PayLink.Wallet.Application;
using PayLink.Wallet.Domain;

namespace PayLink.Wallet.Infrastructure;

// FR-2: the level change is a single UPDATE ... WHERE level = 'Basic', so two admins
// upgrading at the same moment can never produce two "Upgraded" results.
public class EfCustomerLevelStore : ICustomerLevelStore
{
    private readonly WalletDbContext _db;
    public EfCustomerLevelStore(WalletDbContext db) => _db = db;

    public bool TryUpgradeToVerified(Guid customerId) =>
        _db.Customers
            .Where(c => c.Id == customerId && c.VerificationLevel == VerificationLevel.Basic)
            .ExecuteUpdate(s => s.SetProperty(c => c.VerificationLevel, VerificationLevel.Verified)) == 1;

    public bool CustomerExists(Guid customerId) =>
        _db.Customers.AsNoTracking().Any(c => c.Id == customerId);
}
