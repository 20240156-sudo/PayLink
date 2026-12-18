namespace PayLink.API.Notifications;

public sealed class LoggingSender(string channel, ILogger logger) : INotificationSender
{
    public string Channel => channel;

    public Task SendAsync(string contact, string message, CancellationToken ct = default)
    {
        logger.LogInformation("Fake {Channel}: {Message}", channel, message);
        return Task.CompletedTask;
    }
}

public static class NotificationRegistration
{
    public static IServiceCollection AddNotifications(this IServiceCollection services, IConfiguration config)
    {
        var delay = TimeSpan.FromSeconds(config.GetValue("Notifications:RetryDelaySeconds", 5));

        foreach (var channel in new[] { "SMS", "Push" })
            services.AddSingleton<INotificationSender>(sp =>
                new LoggingSender(channel, sp.GetRequiredService<ILogger<LoggingSender>>()));

        services.AddSingleton<PaymentEventPublisher>();
        services.AddSingleton<IPaymentEventPublisher>(
            sp => sp.GetRequiredService<PaymentEventPublisher>());
        services.AddSingleton(sp => new NotificationDispatcher(
    sp.GetServices<INotificationSender>(),
    delay,
    sp.GetRequiredService<ILogger<NotificationDispatcher>>(),
    sp.GetRequiredService<IServiceScopeFactory>()));

        // "Messaging:Enabled" sends events through RabbitMQ; otherwise they stay in process.
        if (config.GetValue<bool>("Messaging:Enabled"))
        {
            services.AddSingleton<IPaymentObserver, RabbitMqPaymentObserver>();
            services.AddHostedService<NotificationConsumer>();
        }
        else
        {
            services.AddSingleton<NotificationQueue>();
            services.AddSingleton<IPaymentObserver>(sp => sp.GetRequiredService<NotificationQueue>());
            services.AddHostedService<NotificationWorker>();
        }

        return services;
    }
}
