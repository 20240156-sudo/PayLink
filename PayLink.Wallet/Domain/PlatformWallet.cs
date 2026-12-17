namespace PayLink.Wallet.Domain;

// The one wallet that belongs to PayLink itself (fee income goes here). It is created by a migration.
public static class PlatformWallet
{
    public static readonly Guid Id = Guid.Parse("a0000000-0000-0000-0000-000000000001");
}