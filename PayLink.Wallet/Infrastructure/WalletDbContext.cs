using Microsoft.EntityFrameworkCore;
using PayLink.Wallet.Domain;

namespace PayLink.Wallet.Infrastructure;

public class WalletDbContext : DbContext
{
    public WalletDbContext(DbContextOptions<WalletDbContext> options) : base(options) { }

    public DbSet<WalletAccount> Wallets => Set<WalletAccount>();
    public DbSet<LedgerEntry> LedgerEntries => Set<LedgerEntry>();

    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Agent> Agents => Set<Agent>();
    public DbSet<StaffUser> StaffUsers => Set<StaffUser>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<WalletAccount>(b =>
        {
            b.ToTable("wallet");
            b.HasKey(w => w.Id);
            b.Property(w => w.Id).ValueGeneratedNever();
            b.Property(w => w.OwnerType).HasConversion<string>().HasMaxLength(20);
            b.Property(w => w.Currency).HasMaxLength(3);
            b.HasIndex(w => w.CustomerId).IsUnique();
            b.HasIndex(w => w.AgentId).IsUnique();
            b.Ignore(w => w.Available);
            b.Ignore(w => w.Held);
            b.HasMany(w => w.Entries).WithOne().HasForeignKey(e => e.WalletId);
            b.HasOne<Customer>().WithOne().HasForeignKey<WalletAccount>(w => w.CustomerId);
            b.HasOne<Agent>().WithOne().HasForeignKey<WalletAccount>(w => w.AgentId);
            b.Navigation(w => w.Entries).HasField("_entries").UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<LedgerEntry>(b =>
        {
            b.ToTable("ledger_entry");
            b.HasKey(e => e.Id);
            b.Property(e => e.Id).ValueGeneratedNever();
            b.Property(e => e.PaymentReference).HasMaxLength(100);
            b.HasIndex(e => e.PaymentReference);
            b.Property(e => e.EntryType).HasConversion<string>().HasMaxLength(30);
            b.Property(e => e.Bucket).HasConversion<string>().HasMaxLength(20);
            b.Property(e => e.Direction).HasConversion<string>().HasMaxLength(10);
            b.Property(e => e.Amount).HasPrecision(18, 2);
            b.Property(e => e.OperationId).HasMaxLength(100).IsRequired();
            b.HasIndex(e => new { e.WalletId, e.OperationId, e.EntryType, e.Bucket }).IsUnique();
        });

        modelBuilder.Entity<Customer>(b =>
        {
            b.ToTable("customer");
            b.HasKey(c => c.Id);
            b.Property(c => c.Name).HasMaxLength(100).IsRequired();
            b.Property(c => c.PhoneNumber).HasMaxLength(20).IsRequired();
            b.HasIndex(c => c.PhoneNumber).IsUnique();
            b.Property(c => c.PasswordHash).HasMaxLength(200).IsRequired();
            b.Property(c => c.VerificationLevel).HasConversion<string>().HasMaxLength(20);
            b.Property(c => c.Status).HasConversion<string>().HasMaxLength(30);
        });

        modelBuilder.Entity<Agent>(b =>
        {
            b.ToTable("agent");
            b.HasKey(a => a.Id);
            b.Property(a => a.Name).HasMaxLength(100).IsRequired();
            b.Property(a => a.TerminalCode).HasMaxLength(30).IsRequired();
            b.HasIndex(a => a.TerminalCode).IsUnique();
            b.Property(a => a.PhoneNumber).HasMaxLength(20).IsRequired();
            b.HasIndex(a => a.PhoneNumber).IsUnique();
            b.Property(a => a.PasswordHash).HasMaxLength(200).IsRequired();
            b.Property(a => a.Status).HasConversion<string>().HasMaxLength(30);
        });

        modelBuilder.Entity<StaffUser>(b =>
        {
            b.ToTable("staff_user");
            b.HasKey(s => s.Id);
            b.Property(s => s.Name).HasMaxLength(100).IsRequired();
            b.Property(s => s.PhoneNumber).HasMaxLength(20).IsRequired();
            b.HasIndex(s => s.PhoneNumber).IsUnique();
            b.Property(s => s.PasswordHash).HasMaxLength(200).IsRequired();
            b.Property(s => s.Role).HasConversion<string>().HasMaxLength(20);
        });

    }
}