namespace PayLink.Wallet.Domain;

public enum VerificationLevel { Basic, Verified }
public enum AccountStatus { Active, Blocked, TemporarilyBlocked }
public enum StaffRole { Admin, Support }

public class Customer
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; init; } = "";
    public string PhoneNumber { get; init; } = "";
    public string PasswordHash { get; set; } = "";
    public VerificationLevel VerificationLevel { get; set; } = VerificationLevel.Basic;
    public AccountStatus Status { get; set; } = AccountStatus.Active;
    public DateTime? BlockedUntil { get; set; }
    public DateTime CreatedAtUtc { get; init; } = DateTime.UtcNow;
}

public class Agent
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; init; } = "";
    public string TerminalCode { get; init; } = "";
    public string PhoneNumber { get; init; } = "";
    public string PasswordHash { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public AccountStatus Status { get; set; } = AccountStatus.Active;
    public DateTime? BlockedUntil { get; set; }
}

public class StaffUser
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; init; } = "";
    public string PhoneNumber { get; init; } = "";
    public string PasswordHash { get; set; } = "";
    public StaffRole Role { get; set; } = StaffRole.Support;
    public bool IsActive { get; set; } = true;
}