using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using PayLink.API.PaymentCore.Infrastructure.Persistence;

namespace PayLink.API.PaymentCore.Infrastructure.Persistence.Migrations;

[DbContext(typeof(PaymentCoreDbContext))]
public sealed class PaymentCoreDbContextModelSnapshot : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder)
    {
        modelBuilder.HasAnnotation("ProductVersion", "10.0.16");
        modelBuilder.Entity<PaymentRow>(b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid");
            b.Property<decimal>("Amount").HasPrecision(18, 2).HasColumnType("numeric(18,2)");
            b.Property<string>("BillerCode").IsRequired().HasMaxLength(30).HasColumnType("character varying(30)");
            b.Property<string>("BillerReference").HasMaxLength(150).HasColumnType("character varying(150)");
            b.Property<DateTime>("CreatedAt").HasColumnType("timestamp with time zone");
            b.Property<Guid>("CustomerId").HasColumnType("uuid");
            b.Property<string>("Currency").IsRequired().HasMaxLength(3).HasColumnType("character varying(3)");
            b.Property<decimal>("FeeAmount").HasPrecision(18, 2).HasColumnType("numeric(18,2)");
            b.Property<Guid>("ServiceId").HasColumnType("uuid");
            b.Property<string>("Status").IsRequired().HasMaxLength(20).HasColumnType("character varying(20)");
            b.Property<decimal>("TotalAmount").HasPrecision(18, 2).HasColumnType("numeric(18,2)");
            b.HasKey("Id");
            b.HasIndex("ServiceId");
            b.HasIndex("BillerCode", "CreatedAt");
            b.HasIndex("CustomerId", "CreatedAt");
            b.ToTable("payment_core_payment");
        });
        modelBuilder.Entity<IdempotencyRow>(b =>
        {
            b.Property<string>("Key").HasMaxLength(128).HasColumnType("character varying(128)");
            b.Property<DateTime>("CreatedAt").HasColumnType("timestamp with time zone");
            b.Property<bool>("IsCompleted").HasColumnType("boolean");
            b.Property<Guid>("PaymentId").HasColumnType("uuid");
            b.Property<string>("RequestHash").IsRequired().HasMaxLength(128).HasColumnType("character varying(128)");
            b.Property<string>("ResponseBody").IsRequired().HasColumnType("text");
            b.Property<int>("ResponseStatusCode").HasColumnType("integer");
            b.HasKey("Key");
            b.HasIndex("CreatedAt");
            b.ToTable("payment_core_idempotency");
        });
    }
}
