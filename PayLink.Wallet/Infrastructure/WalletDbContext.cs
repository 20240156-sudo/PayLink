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

    public DbSet<BillerRecord> Billers => Set<BillerRecord>();
    public DbSet<BillerServiceRecord> BillerServices => Set<BillerServiceRecord>();
    public DbSet<AuditLogEntry> AuditLogs => Set<AuditLogEntry>();

    public DbSet<RefundRecord> Refunds => Set<RefundRecord>();
    public DbSet<CommissionAdjustment> CommissionAdjustments => Set<CommissionAdjustment>();
    public DbSet<SystemConfigEntry> SystemConfig => Set<SystemConfigEntry>();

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
            b.HasData(new WalletAccount { Id = PlatformWallet.Id, OwnerType = WalletOwnerType.Platform });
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

        modelBuilder.Entity<BillerRecord>(b =>
        {
            b.ToTable("biller");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).ValueGeneratedNever();
            b.Property(x => x.Code).HasMaxLength(30).IsRequired();
            b.HasIndex(x => x.Code).IsUnique();
            b.Property(x => x.Name).HasMaxLength(100).IsRequired();
            b.Property(x => x.ProtocolType).HasMaxLength(20).IsRequired();

            b.HasData(
                new BillerRecord { Id = CatalogSeedIds.ElectroCo, Code = "ELECTROCO", Name = "ElectroCo", ProtocolType = "REST", IsActive = true },
                new BillerRecord { Id = CatalogSeedIds.AquaCo, Code = "AQUACO", Name = "AquaCo", ProtocolType = "SOAP", IsActive = true },
                new BillerRecord { Id = CatalogSeedIds.TopUpNet, Code = "TOPUPNET", Name = "TopUpNet", ProtocolType = "REST", IsActive = true },
                new BillerRecord { Id = CatalogSeedIds.NetCo, Code = "NETCO", Name = "NetCo", ProtocolType = "BATCH_CSV", IsActive = true });
        });

        modelBuilder.Entity<BillerServiceRecord>(b =>
        {
            b.ToTable("biller_service");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).ValueGeneratedNever();
            b.Property(x => x.Name).HasMaxLength(100).IsRequired();
            b.Property(x => x.Category).HasMaxLength(30).IsRequired();
            b.Property(x => x.MinAmount).HasPrecision(18, 2);
            b.Property(x => x.MaxAmount).HasPrecision(18, 2);
            b.Property(x => x.RequiredFields).HasMaxLength(200).IsRequired();
            b.HasOne<BillerRecord>().WithMany().HasForeignKey(x => x.BillerId);

            b.HasData(
                new BillerServiceRecord { Id = CatalogSeedIds.ElectricityService, BillerId = CatalogSeedIds.ElectroCo, Name = "Electricity bill", Category = "Electricity", SupportsInquiry = true, IsActive = true, MinAmount = 5m, MaxAmount = 10000m, RequiredFields = "meterNumber" },
                new BillerServiceRecord { Id = CatalogSeedIds.WaterService, BillerId = CatalogSeedIds.AquaCo, Name = "Water bill", Category = "Water", SupportsInquiry = true, IsActive = true, MinAmount = 5m, MaxAmount = 10000m, RequiredFields = "accountNumber" },
                new BillerServiceRecord { Id = CatalogSeedIds.MobileTopUpService, BillerId = CatalogSeedIds.TopUpNet, Name = "Mobile top-up", Category = "MobileTopUp", SupportsInquiry = false, IsActive = true, MinAmount = 5m, MaxAmount = 1000m, RequiredFields = "mobileNumber" },
                new BillerServiceRecord { Id = CatalogSeedIds.InternetService, BillerId = CatalogSeedIds.NetCo, Name = "Internet bill", Category = "Internet", SupportsInquiry = false, IsActive = true, MinAmount = 5m, MaxAmount = 10000m, RequiredFields = "landlineNumber" });
        });

        modelBuilder.Entity<AuditLogEntry>(b =>
        {
            b.ToTable("audit_log");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).ValueGeneratedNever();
            b.Property(x => x.Action).HasMaxLength(50).IsRequired();
            b.Property(x => x.EntityType).HasMaxLength(50).IsRequired();
            b.Property(x => x.EntityId).HasMaxLength(100).IsRequired();
            b.Property(x => x.Details).HasMaxLength(1000);
            b.HasIndex(x => x.CreatedAtUtc);
        });

        modelBuilder.Entity<RefundRecord>(b =>
        {
            b.ToTable("refund");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).ValueGeneratedNever();
            b.Property(x => x.PaymentReference).HasMaxLength(100).IsRequired();
            b.Property(x => x.OperationId).HasMaxLength(100).IsRequired();
            b.Property(x => x.Amount).HasPrecision(18, 2);
            b.Property(x => x.Reason).HasMaxLength(200);
            b.HasIndex(x => x.PaymentReference);
            b.HasOne<WalletAccount>().WithMany().HasForeignKey(x => x.WalletId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CommissionAdjustment>(b =>
        {
            b.ToTable("commission_adjustment");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).ValueGeneratedNever();
            b.Property(x => x.PaymentReference).HasMaxLength(100).IsRequired();
            b.Property(x => x.OperationId).HasMaxLength(100).IsRequired();
            b.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
            b.Property(x => x.Amount).HasPrecision(18, 2);
            b.Property(x => x.Rate).HasPrecision(5, 4);
            b.HasOne<Agent>().WithMany().HasForeignKey(x => x.AgentId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SystemConfigEntry>(b =>
        {
            b.ToTable("system_config");
            b.HasKey(x => x.Key);
            b.Property(x => x.Key).HasMaxLength(100);
            b.Property(x => x.Value).HasMaxLength(200).IsRequired();

            b.HasData(new SystemConfigEntry
            {
                Key = ConfigKeys.CommissionRate,
                Value = "0.40",
                UpdatedAtUtc = new DateTime(2026, 12, 17, 0, 0, 0, DateTimeKind.Utc)
            });
        });
    }
}