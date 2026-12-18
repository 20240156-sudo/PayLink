using Microsoft.EntityFrameworkCore;
using PayLink.API.PaymentCore.Infrastructure.Persistence;

namespace PayLink.Tests.PaymentCore.Infrastructure;

public class EfPaymentCoreModelTests
{
    [Fact]
    public void PaymentCoreDbContext_ConfiguresPaymentHistoryAndDecimalPrecisionCorrectly()
    {
        var options = new DbContextOptionsBuilder<PaymentCoreDbContext>()
            .UseNpgsql("Host=localhost;Database=DesignTimeOnly;Username=x;Password=x")
            .Options;

        using var db = new PaymentCoreDbContext(options);
        var model = db.Model;

        var paymentEntity = model.FindEntityType(typeof(PaymentRow))!;
        Assert.Equal("payment_core_payment", paymentEntity.GetTableName());
        Assert.Equal(18, paymentEntity.FindProperty(nameof(PaymentRow.Amount))!.GetPrecision());
        Assert.Equal(2, paymentEntity.FindProperty(nameof(PaymentRow.Amount))!.GetScale());
        Assert.Equal(18, paymentEntity.FindProperty(nameof(PaymentRow.FeeAmount))!.GetPrecision());
        Assert.Equal(2, paymentEntity.FindProperty(nameof(PaymentRow.FeeAmount))!.GetScale());
        Assert.Equal(18, paymentEntity.FindProperty(nameof(PaymentRow.TotalAmount))!.GetPrecision());
        Assert.Equal(2, paymentEntity.FindProperty(nameof(PaymentRow.TotalAmount))!.GetScale());
        Assert.Contains(
            paymentEntity.GetIndexes(),
            idx => idx.Properties.Select(p => p.Name).SequenceEqual([nameof(PaymentRow.BillerReference)]));

        var historyEntity = model.FindEntityType(typeof(PaymentStatusHistoryRow))!;
        Assert.Equal("payment_core_status_history", historyEntity.GetTableName());
        Assert.Equal(20, historyEntity.FindProperty(nameof(PaymentStatusHistoryRow.FromStatus))!.GetMaxLength());
        Assert.Equal(20, historyEntity.FindProperty(nameof(PaymentStatusHistoryRow.ToStatus))!.GetMaxLength());
        Assert.Equal(100, historyEntity.FindProperty(nameof(PaymentStatusHistoryRow.ChangedBy))!.GetMaxLength());
        Assert.Equal(500, historyEntity.FindProperty(nameof(PaymentStatusHistoryRow.Reason))!.GetMaxLength());

        var fk = Assert.Single(historyEntity.GetForeignKeys());
        Assert.Equal(typeof(PaymentRow), fk.PrincipalEntityType.ClrType);
        Assert.Equal(DeleteBehavior.Restrict, fk.DeleteBehavior);

        Assert.Contains(
            historyEntity.GetIndexes(),
            idx => idx.Properties.Select(p => p.Name).SequenceEqual([
                nameof(PaymentStatusHistoryRow.PaymentId),
                nameof(PaymentStatusHistoryRow.ChangedAt),
                nameof(PaymentStatusHistoryRow.Id)
            ]));

        var idempotencyEntity = model.FindEntityType(typeof(IdempotencyRow))!;
        Assert.Equal("payment_core_idempotency", idempotencyEntity.GetTableName());
        Assert.Equal([nameof(IdempotencyRow.Key)], idempotencyEntity.FindPrimaryKey()!.Properties.Select(p => p.Name));
    }
}
