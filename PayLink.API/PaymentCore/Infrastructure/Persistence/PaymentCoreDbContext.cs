using Microsoft.EntityFrameworkCore;

namespace PayLink.API.PaymentCore.Infrastructure.Persistence;

public sealed class PaymentCoreDbContext(DbContextOptions<PaymentCoreDbContext> options) : DbContext(options)
{
    public DbSet<PaymentRow> Payments => Set<PaymentRow>();
    public DbSet<IdempotencyRow> IdempotencyRecords => Set<IdempotencyRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<PaymentRow>(b =>
        {
            b.ToTable("payment_core_payment");
            b.HasKey(x => x.Id);
            b.Property(x => x.BillerCode).HasMaxLength(30).IsRequired();
            b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
            b.Property(x => x.Amount).HasPrecision(18, 2);
            b.Property(x => x.FeeAmount).HasPrecision(18, 2);
            b.Property(x => x.TotalAmount).HasPrecision(18, 2);
            b.Property(x => x.BillerReference).HasMaxLength(150);
            b.HasIndex(x => new { x.BillerCode, x.CreatedAt });
            b.HasIndex(x => new { x.CustomerId, x.CreatedAt });
            b.HasIndex(x => x.ServiceId);
        });

        modelBuilder.Entity<IdempotencyRow>(b =>
        {
            b.ToTable("payment_core_idempotency");
            b.HasKey(x => x.Key);
            b.Property(x => x.Key).HasMaxLength(128);
            b.Property(x => x.RequestHash).HasMaxLength(128).IsRequired();
            b.Property(x => x.ResponseBody).HasColumnType("text");
            b.HasIndex(x => x.CreatedAt);
        });
    }
}

public sealed class PaymentRow
{
    public Guid Id { get; set; }
    public Guid CustomerId { get; set; }
    public Guid ServiceId { get; set; }
    public string BillerCode { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public decimal FeeAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public string Currency { get; set; } = string.Empty;
    public string? BillerReference { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

public sealed class IdempotencyRow
{
    public string Key { get; set; } = string.Empty;
    public string RequestHash { get; set; } = string.Empty;
    public Guid PaymentId { get; set; }
    public int ResponseStatusCode { get; set; }
    public string ResponseBody { get; set; } = string.Empty;
    public bool IsCompleted { get; set; }
    public DateTime CreatedAt { get; set; }
}
