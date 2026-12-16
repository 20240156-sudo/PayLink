using PayLink.Wallet.Domain;

namespace PayLink.Wallet.Application;

// The facts login needs about any account (customer, agent or staff)
public record AccountRecord(Guid Id, string Role, string PasswordHash,
    AccountStatus Status, DateTime? BlockedUntil, bool IsActive);

public record LoginResult(bool Success, string? Error, Guid? UserId, string? Role);

public interface IAccountRepository
{
    AccountRecord? FindByPhone(string phoneNumber);   // empty if no such phone
}

public class AuthService
{
    private readonly IAccountRepository _accounts;
    public AuthService(IAccountRepository accounts) => _accounts = accounts;

    public LoginResult Login(string phoneNumber, string password, DateTime nowUtc)
    {
        var account = _accounts.FindByPhone(phoneNumber);

        // same error for unknown phone and wrong password
        if (account is null || !PasswordHasher.Verify(password, account.PasswordHash))
            return new LoginResult(false, "INVALID_CREDENTIALS", null, null);

        var blocked = account.Status == AccountStatus.Blocked
            || (account.Status == AccountStatus.TemporarilyBlocked && account.BlockedUntil > nowUtc)
            || !account.IsActive;

        if (blocked)
            return new LoginResult(false, "ACCOUNT_BLOCKED", null, null);

        return new LoginResult(true, null, account.Id, account.Role);
    }
}