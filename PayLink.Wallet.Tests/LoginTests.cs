using PayLink.Wallet.Application;
using PayLink.Wallet.Domain;

namespace PayLink.Wallet.Tests;

// A pretend account cabinet kept in memory
public class FakeAccountRepository : IAccountRepository
{
    private readonly Dictionary<string, AccountRecord> _byPhone = new();
    public void Add(string phone, AccountRecord record) => _byPhone[phone] = record;
    public AccountRecord? FindByPhone(string phoneNumber) =>
        _byPhone.TryGetValue(phoneNumber, out var r) ? r : null;
}

public class LoginTests
{
    private readonly FakeAccountRepository _repo = new();
    private AuthService Service() => new(_repo);
    private static readonly DateTime Now = new(2026, 12, 16, 12, 0, 0, DateTimeKind.Utc);

    private static AccountRecord Account(string role, string password,
        AccountStatus status = AccountStatus.Active, DateTime? blockedUntil = null, bool isActive = true)
        => new(Guid.NewGuid(), role, PasswordHasher.Hash(password), status, blockedUntil, isActive);

    [Fact]
    public void Login_CorrectCredentials_ReturnsUserIdAndRole()
    {
        var account = Account("Customer", "secret123");
        _repo.Add("01012345678", account);

        var result = Service().Login("01012345678", "secret123", Now);

        Assert.True(result.Success);
        Assert.Equal(account.Id, result.UserId);
        Assert.Equal("Customer", result.Role);
    }

    [Fact]
    public void Login_StaffAccount_ReturnsItsRole()
    {
        _repo.Add("01099999999", Account("Admin", "adminpass"));

        var result = Service().Login("01099999999", "adminpass", Now);

        Assert.True(result.Success);
        Assert.Equal("Admin", result.Role);
    }

    [Fact]
    public void Login_WrongPassword_IsRejected()
    {
        _repo.Add("01012345678", Account("Customer", "secret123"));

        var result = Service().Login("01012345678", "wrong", Now);

        Assert.False(result.Success);
        Assert.Equal("INVALID_CREDENTIALS", result.Error);
    }

    [Fact]
    public void Login_UnknownPhone_GivesSameErrorAsWrongPassword()
    {
        var result = Service().Login("01000000000", "whatever", Now);

        Assert.False(result.Success);
        Assert.Equal("INVALID_CREDENTIALS", result.Error);
    }

    [Fact]
    public void Login_BlockedAccount_IsRejected_EvenWithCorrectPassword()
    {
        _repo.Add("01012345678", Account("Customer", "secret123", AccountStatus.Blocked));

        var result = Service().Login("01012345678", "secret123", Now);

        Assert.False(result.Success);
        Assert.Equal("ACCOUNT_BLOCKED", result.Error);
    }

    [Fact]
    public void Login_TemporaryBlockStillActive_IsRejected()
    {
        _repo.Add("01012345678",
            Account("Customer", "secret123", AccountStatus.TemporarilyBlocked, Now.AddMinutes(10)));

        var result = Service().Login("01012345678", "secret123", Now);

        Assert.False(result.Success);
        Assert.Equal("ACCOUNT_BLOCKED", result.Error);
    }

    [Fact]
    public void Login_TemporaryBlockExpired_Succeeds()
    {
        _repo.Add("01012345678",
            Account("Customer", "secret123", AccountStatus.TemporarilyBlocked, Now.AddMinutes(-1)));

        var result = Service().Login("01012345678", "secret123", Now);

        Assert.True(result.Success);
    }

    [Fact]
    public void Login_InactiveAccount_IsRejected()
    {
        _repo.Add("01012345678", Account("Agent", "secret123", isActive: false));

        var result = Service().Login("01012345678", "secret123", Now);

        Assert.False(result.Success);
        Assert.Equal("ACCOUNT_BLOCKED", result.Error);
    }
}