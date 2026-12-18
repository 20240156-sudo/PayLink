using Microsoft.EntityFrameworkCore;

namespace PayLink.API.PaymentCore.Infrastructure;

public sealed class PaymentDbContext : DbContext
{
    public PaymentDbContext(
        DbContextOptions<PaymentDbContext> options)
        : base(options)
    {
    }

    public DbSet<PaymentRow> Payments => Set<PaymentRow>();

    public DbSet<IdempotencyRow> IdempotencyRecords =>
        Set<IdempotencyRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<PaymentRow>(entity =>
        {
            entity.ToTable("payment_core_payments");

            entity.HasKey(p => p.Id);

            entity.Property(p => p.Amount)
                .HasPrecision(18, 2);

            entity.Property(p => p.FeeAmount)
                .HasPrecision(18, 2);

            entity.Property(p => p.Currency)
                .HasMaxLength(3)
                .IsRequired();

            entity.Property(p => p.Status)
                .HasConversion<string>()
                .HasMaxLength(30);

            entity.Property(p => p.BillerCode)
                .HasMaxLength(50)
                .IsRequired();

            entity.Property(p => p.CustomerContact)
                .HasMaxLength(256)
                .IsRequired();

            entity.Property(p => p.BillerReference)
                .HasMaxLength(128);

            entity.Property(p => p.FailureReason)
                .HasMaxLength(512);

            entity.HasIndex(p => p.CreatedAt);
            entity.HasIndex(p => new { p.BillerCode, p.CreatedAt });
        });

        modelBuilder.Entity<IdempotencyRow>(entity =>
        {
            entity.ToTable("payment_idempotency");

            entity.HasKey(x => x.Key);

            entity.Property(x => x.Key)
                .HasMaxLength(128);

            entity.Property(x => x.RequestHash)
                .HasMaxLength(64)
                .IsRequired();

            entity.Property(x => x.ResponseBody)
                .HasColumnType("text");

            entity.HasIndex(x => x.PaymentId);
        });
    }
}

public sealed class PaymentRow
{
    public Guid Id { get; set; }

    public decimal Amount { get; set; }

    public string Currency { get; set; } = "EGP";

    public PayLink.API.PaymentCore.Domain.PaymentStatus Status
        { get; set; }

    public DateTime CreatedAt { get; set; }

    public Guid CustomerId { get; set; }

    public Guid BillerId { get; set; }

    public Guid ServiceId { get; set; }

    public Guid? AgentId { get; set; }

    public string BillerCode { get; set; } = string.Empty;

    public decimal FeeAmount { get; set; }

    public string CustomerContact { get; set; } = string.Empty;

    public string? BillerReference { get; set; }

    public string? FailureReason { get; set; }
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
