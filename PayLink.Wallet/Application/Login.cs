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

    // "now" is passed in so tests can choose the time
    public LoginResult Login(string phoneNumber, string password, DateTime nowUtc)
        => throw new NotImplementedException();
}