
using Microsoft.EntityFrameworkCore;
using PayLink.API.PaymentCore.Infrastructure.Persistence;

namespace PayLink.API.Notifications;

public interface INotificationDeliveryStore
{
    Task<NotificationDeliveryRow?> FindAsync(
        string paymentReference,
        string channel,
        CancellationToken ct = default);

    Task SaveAsync(
        NotificationDeliveryRow delivery,
        CancellationToken ct = default);
}

public sealed class EfNotificationDeliveryStore(PaymentCoreDbContext db)
    : INotificationDeliveryStore
{
    public Task<NotificationDeliveryRow?> FindAsync(
        string paymentReference,
        string channel,
        CancellationToken ct = default)
    {
        return db.NotificationDeliveries.FirstOrDefaultAsync(
            x => x.PaymentReference == paymentReference
                 && x.Channel == channel,
            ct);
    }

    public async Task SaveAsync(
        NotificationDeliveryRow delivery,
        CancellationToken ct = default)
    {
        var existing = await FindAsync(
            delivery.PaymentReference,
            delivery.Channel,
            ct);

        if (existing is null)
        {
            db.NotificationDeliveries.Add(delivery);
        }
        else
        {
            existing.Status = delivery.Status;
            existing.Attempts = delivery.Attempts;
            existing.LastError = delivery.LastError;
            existing.UpdatedAt = delivery.UpdatedAt;
        }

        await db.SaveChangesAsync(ct);
    }
}
