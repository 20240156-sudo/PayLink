using System.Security.Cryptography;
using PayLink.Wallet.Domain;

namespace PayLink.Wallet.Application;

public record RegistrationResult(bool Success, string? Error, Customer? Customer, WalletAccount? Wallet);

public interface ICustomerRepository
{
    bool PhoneExists(string phoneNumber);
    void Add(Customer customer, WalletAccount wallet);
}

public class RegistrationService
{
    private readonly ICustomerRepository _customers;
    public RegistrationService(ICustomerRepository customers) => _customers = customers;

    public RegistrationResult Register(string name, string phoneNumber, string password)
    {
        // 1. Check the form; stop early and save nothing if it is wrong
        if (string.IsNullOrWhiteSpace(name) || !IsValidPhone(phoneNumber) || password is null || password.Length < 6)
            return new RegistrationResult(false, "VALIDATION_ERROR", null, null);

        // 2. Phone number already a member?
        if (_customers.PhoneExists(phoneNumber))
            return new RegistrationResult(false, "PHONE_ALREADY_REGISTERED", null, null);

        // 3. Create the customer (password locked as a hash) and an empty wallet
        var customer = new Customer
        {
            Name = name.Trim(),
            PhoneNumber = phoneNumber,
            PasswordHash = PasswordHasher.Hash(password)
        };
        var wallet = new WalletAccount { OwnerType = WalletOwnerType.Customer, CustomerId = customer.Id };

        _customers.Add(customer, wallet);
        return new RegistrationResult(true, null, customer, wallet);
    }

    // 11 digits, starts with 01, characters 0-9 only
    private static bool IsValidPhone(string phone) =>
        !string.IsNullOrEmpty(phone) && phone.Length == 11 && phone.StartsWith("01")
        && phone.All(c => c >= '0' && c <= '9');
}

public static class PasswordHasher
{
    private const int SaltSize = 16, KeySize = 32, Iterations = 100_000;

    public static string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var key = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, KeySize);
        return $"{Iterations}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(key)}";
    }

    public static bool Verify(string password, string hash)
    {
        var parts = hash.Split('.');
        if (parts.Length != 3) return false;

        var iterations = int.Parse(parts[0]);
        var salt = Convert.FromBase64String(parts[1]);
        var expected = Convert.FromBase64String(parts[2]);
        var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }
}