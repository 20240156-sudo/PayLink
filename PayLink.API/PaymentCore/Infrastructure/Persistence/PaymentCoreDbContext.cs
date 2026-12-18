
using Microsoft.EntityFrameworkCore;

namespace PayLink.API.PaymentCore.Infrastructure.Persistence;

public sealed class PaymentCoreDbContext(DbContextOptions<PaymentCoreDbContext> options) : DbContext(options)
{
    public DbSet<PaymentRow> Payments => Set<PaymentRow>();
    public DbSet<PaymentStatusHistoryRow> PaymentStatusHistory => Set<PaymentStatusHistoryRow>();
    public DbSet<IdempotencyRow> IdempotencyRecords => Set<IdempotencyRow>();
    public DbSet<NotificationDeliveryRow> NotificationDeliveries => Set<NotificationDeliveryRow>();
    public DbSet<ReconciliationReportRow> ReconciliationReports => Set<ReconciliationReportRow>();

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
            b.HasIndex(x => x.BillerReference);
            b.HasIndex(x => new { x.BillerCode, x.CreatedAt });
            b.HasIndex(x => new { x.CustomerId, x.CreatedAt });
            b.HasIndex(x => x.ServiceId);
        });

        modelBuilder.Entity<PaymentStatusHistoryRow>(b =>
        {
            b.ToTable("payment_core_status_history");
            b.HasKey(x => x.Id);
            b.Property(x => x.FromStatus).HasMaxLength(20);
            b.Property(x => x.ToStatus).HasMaxLength(20).IsRequired();
            b.Property(x => x.ChangedBy).HasMaxLength(100).IsRequired();
            b.Property(x => x.Reason).HasMaxLength(500);
            b.HasIndex(x => new { x.PaymentId, x.ChangedAt, x.Id });
            b.HasOne<PaymentRow>()
                .WithMany()
                .HasForeignKey(x => x.PaymentId)
                .OnDelete(DeleteBehavior.Restrict);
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

        modelBuilder.Entity<NotificationDeliveryRow>(b =>
        {
            b.ToTable("notification_delivery");
            b.HasKey(x => new { x.PaymentReference, x.Channel });
            b.Property(x => x.PaymentReference).HasMaxLength(150).IsRequired();
            b.Property(x => x.Channel).HasMaxLength(30).IsRequired();
            b.Property(x => x.Status).HasMaxLength(20).IsRequired();
            b.Property(x => x.LastError).HasColumnType("text");
            b.HasIndex(x => x.UpdatedAt);
        });

        modelBuilder.Entity<ReconciliationReportRow>(b =>
        {
            b.ToTable("reconciliation_report");
            b.HasKey(x => x.Id);
            b.Property(x => x.BillerCode).HasMaxLength(30).IsRequired();
            b.Property(x => x.DifferencesJson).HasColumnType("text").IsRequired();
            b.HasIndex(x => new { x.BillerCode, x.Day });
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

public sealed class NotificationDeliveryRow
{
    public string PaymentReference { get; set; } = string.Empty;
    public string Channel { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int Attempts { get; set; }
    public string? LastError { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public sealed class ReconciliationReportRow
{
    public Guid Id { get; set; }
    public string BillerCode { get; set; } = string.Empty;
    public DateOnly Day { get; set; }
    public string DifferencesJson { get; set; } = "[]";
    public DateTime CreatedAt { get; set; }
}
public sealed class PaymentStatusHistoryRow
{
    public Guid Id { get; set; }

    public Guid PaymentId { get; set; }

    public string? FromStatus { get; set; }

    public string ToStatus { get; set; } = string.Empty;

    public DateTime ChangedAt { get; set; }

    public string ChangedBy { get; set; } = "SYSTEM";

    public string? Reason { get; set; }
}
