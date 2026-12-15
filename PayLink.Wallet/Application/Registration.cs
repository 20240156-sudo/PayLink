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
        => throw new NotImplementedException();
}

public static class PasswordHasher
{
    public static string Hash(string password) => throw new NotImplementedException();
    public static bool Verify(string password, string hash) => throw new NotImplementedException();
}