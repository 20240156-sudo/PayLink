using Microsoft.Extensions.Logging.Abstractions;
using PayLink.API.Notifications;

namespace PayLink.Tests.Notifications;

public class NotificationTests
{
    private sealed class FakeSender(string channel, bool fails) : INotificationSender
    {
        public int Calls { get; private set; }
        public string Channel => channel;

        public Task SendAsync(string contact, string message, CancellationToken ct = default)
        {
            Calls++;
            return fails ? Task.FromException(new HttpRequestException("down")) : Task.CompletedTask;
        }
    }

    private static readonly PaymentFinished Payment = new("P-1", "0100", PaymentOutcome.Completed);

    [Fact]
    public async Task SmsDown_IsRetriedThreeTimes_ThenUndelivered()
    {
        var sms = new FakeSender("SMS", fails: true);
        var push = new FakeSender("Push", fails: false);
        var dispatcher = new NotificationDispatcher(
            [sms, push], TimeSpan.Zero, NullLogger<NotificationDispatcher>.Instance);

        var results = await dispatcher.DispatchAsync(Payment);

        Assert.Equal(4, sms.Calls);
        Assert.Contains(new DeliveryResult("SMS", DeliveryStatus.Undelivered, 4), results);
        Assert.Contains(new DeliveryResult("Push", DeliveryStatus.Delivered, 1), results);
    }

    [Fact]
    public async Task PublishingPayment_DoesNotWaitForSms()
    {
        var queue = new NotificationQueue();
        var publisher = new PaymentEventPublisher([queue], NullLogger<PaymentEventPublisher>.Instance);

        // No worker is running, yet publishing completes.
        await publisher.PublishAsync(Payment).WaitAsync(TimeSpan.FromSeconds(1));
    }
}
