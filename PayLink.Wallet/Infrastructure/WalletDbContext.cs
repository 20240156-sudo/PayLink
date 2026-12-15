using Microsoft.EntityFrameworkCore;
using PayLink.Wallet.Domain;

namespace PayLink.Wallet.Infrastructure;

public class WalletDbContext : DbContext
{
    public WalletDbContext(DbContextOptions<WalletDbContext> options) : base(options) { }

    public DbSet<WalletAccount> Wallets => Set<WalletAccount>();
    public DbSet<LedgerEntry> LedgerEntries => Set<LedgerEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<WalletAccount>(b =>
        {
            b.ToTable("wallet");
            b.HasKey(w => w.Id);
            b.Property(w => w.OwnerType).HasConversion<string>().HasMaxLength(20);
            b.Property(w => w.Currency).HasMaxLength(3);
            b.HasIndex(w => w.CustomerId).IsUnique();
            b.HasIndex(w => w.AgentId).IsUnique();
            b.Ignore(w => w.Available);
            b.Ignore(w => w.Held);
            b.HasMany(w => w.Entries).WithOne().HasForeignKey(e => e.WalletId);
            b.Navigation(w => w.Entries).HasField("_entries").UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<LedgerEntry>(b =>
        {
            b.ToTable("ledger_entry");
            b.HasKey(e => e.Id);
            b.Property(e => e.EntryType).HasConversion<string>().HasMaxLength(30);
            b.Property(e => e.Bucket).HasConversion<string>().HasMaxLength(20);
            b.Property(e => e.Direction).HasConversion<string>().HasMaxLength(10);
            b.Property(e => e.Amount).HasPrecision(18, 2);
            b.Property(e => e.OperationId).HasMaxLength(100).IsRequired();
            b.HasIndex(e => new { e.WalletId, e.OperationId, e.EntryType, e.Bucket }).IsUnique();
        });
    }
}