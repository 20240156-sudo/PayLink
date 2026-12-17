using Microsoft.EntityFrameworkCore;
using PayLink.Wallet.Application;
using PayLink.Wallet.Application.Fraud;
using PayLink.Wallet.Contracts;
using PayLink.Wallet.Domain;

namespace PayLink.Wallet.Infrastructure;

// Login: looks for the phone in customers, then agents, then staff
public class EfAccountRepository : IAccountRepository
{
    private readonly WalletDbContext _db;
    public EfAccountRepository(WalletDbContext db) => _db = db;

    public AccountRecord? FindByPhone(string phoneNumber)
    {
        var customer = _db.Customers.AsNoTracking().FirstOrDefault(c => c.PhoneNumber == phoneNumber);
        if (customer is not null)
            return new AccountRecord(customer.Id, "Customer", customer.PasswordHash,
                customer.Status, customer.BlockedUntil, true);

        var agent = _db.Agents.AsNoTracking().FirstOrDefault(a => a.PhoneNumber == phoneNumber);
        if (agent is not null)
            return new AccountRecord(agent.Id, "Agent", agent.PasswordHash,
                agent.Status, agent.BlockedUntil, agent.IsActive);

        var staff = _db.StaffUsers.AsNoTracking().FirstOrDefault(s => s.PhoneNumber == phoneNumber);
        if (staff is not null)
            return new AccountRecord(staff.Id, staff.Role.ToString(), staff.PasswordHash,
                AccountStatus.Active, null, staff.IsActive);

        return null;
    }
}

// Registration: customer and wallet are saved together in ONE SaveChanges (one transaction)
public class EfCustomerRepository : ICustomerRepository
{
    private readonly WalletDbContext _db;
    public EfCustomerRepository(WalletDbContext db) => _db = db;

    public bool PhoneExists(string phoneNumber) =>
        _db.Customers.Any(c => c.PhoneNumber == phoneNumber)
        || _db.Agents.Any(a => a.PhoneNumber == phoneNumber)
        || _db.StaffUsers.Any(s => s.PhoneNumber == phoneNumber);

    public void Add(Customer customer, WalletAccount wallet)
    {
        _db.Customers.Add(customer);
        _db.Wallets.Add(wallet);
        _db.SaveChanges();
    }
}

// Top-up / balance / history: loads the wallet with its ledger and saves the NEW ledger rows
public class EfWalletRepository : IWalletRepository
{
    private readonly WalletDbContext _db;
    public EfWalletRepository(WalletDbContext db) => _db = db;

    public WalletAccount? FindByCustomerId(Guid customerId) =>
        _db.Wallets.Include(w => w.Entries).FirstOrDefault(w => w.CustomerId == customerId);

    public void Save(WalletAccount wallet)
    {
        if (_db.Entry(wallet).State == EntityState.Detached)
            _db.Wallets.Add(wallet);

        // ledger rows created by TopUp/Hold/... are not tracked yet: mark them as new
        foreach (var entry in wallet.Entries)
        {
            if (_db.Entry(entry).State == EntityState.Detached)
                _db.LedgerEntries.Add(entry);
        }

        _db.SaveChanges();
    }
}

// Fraud chain: reads the customer's level/status and applies the 10-minute temporary block
public class EfFraudAccountStore : IFraudAccountStore
{
    private readonly WalletDbContext _db;
    public EfFraudAccountStore(WalletDbContext db) => _db = db;

    public FraudAccount? Find(Guid customerId) =>
        _db.Customers.AsNoTracking()
            .Where(c => c.Id == customerId)
            .Select(c => new FraudAccount(c.Id, c.VerificationLevel, c.Status, c.BlockedUntil))
            .FirstOrDefault();

    public void BlockTemporarily(Guid customerId, DateTime untilUtc) =>
        _db.Customers
            .Where(c => c.Id == customerId)
            .ExecuteUpdate(s => s
                .SetProperty(c => c.Status, AccountStatus.TemporarilyBlocked)
                .SetProperty(c => c.BlockedUntil, (DateTime?)untilUtc));
}

public class EfBillerCatalog : IBillerCatalog
{
    private readonly WalletDbContext _db;
    public EfBillerCatalog(WalletDbContext db) => _db = db;

    public async Task<BillerInfo?> GetBillerAsync(Guid billerId)
    {
        var b = await _db.Billers.AsNoTracking().FirstOrDefaultAsync(x => x.Id == billerId);
        return b is null ? null : new BillerInfo(b.Id, b.Code, b.Name, b.ProtocolType, b.IsActive);
    }

    public async Task<BillerInfo?> GetBillerByCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        var normalized = code.Trim().ToUpperInvariant();
        var b = await _db.Billers.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Code.ToUpper() == normalized, cancellationToken);
        return b is null ? null : new BillerInfo(b.Id, b.Code, b.Name, b.ProtocolType, b.IsActive);
    }

    public async Task<BillerServiceInfo?> GetServiceAsync(Guid serviceId)
    {
        var s = await _db.BillerServices.AsNoTracking().FirstOrDefaultAsync(x => x.Id == serviceId);
        return s is null ? null : ToInfo(s);
    }

    public async Task<IReadOnlyList<BillerServiceInfo>> GetServicesForBillerAsync(Guid billerId)
    {
        var rows = await _db.BillerServices.AsNoTracking()
            .Where(x => x.BillerId == billerId)
            .OrderBy(x => x.Name)
            .ToListAsync();
        return rows.Select(ToInfo).ToList();
    }

    private static BillerServiceInfo ToInfo(BillerServiceRecord s) =>
        new(s.Id, s.BillerId, s.Name, s.Category, s.SupportsInquiry, s.IsActive,
            s.MinAmount, s.MaxAmount,
            s.RequiredFields.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
}