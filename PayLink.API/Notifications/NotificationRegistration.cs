using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace PayLink.API.Notifications;

/// <summary>
/// Sends notifications to a configured HTTP provider/gateway. The gateway is
/// responsible for adapting this common payload to its SMS or push vendor API.
/// </summary>
public sealed class HttpNotificationSender(
    string channel,
    HttpClient httpClient,
    IConfiguration configuration,
    ILogger<HttpNotificationSender> logger) : INotificationSender
{
    public string Channel => channel;

    public async Task SendAsync(
        string contact,
        string message,
        CancellationToken ct = default)
    {
        var section = configuration.GetSection($"Notifications:Providers:{channel}");
        var endpoint = section["Endpoint"];
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var endpointUri) ||
            (endpointUri.Scheme != Uri.UriSchemeHttps &&
             !(endpointUri.Scheme == Uri.UriSchemeHttp &&
               (endpointUri.Host == "localhost" || endpointUri.Host == "127.0.0.1"))))
        {
            throw new InvalidOperationException(
                $"Notifications:Providers:{channel}:Endpoint must be configured with an HTTPS URL (HTTP is allowed only for localhost).");
        }

        var apiKey = section["ApiKey"];
        using var request = new HttpRequestMessage(HttpMethod.Post, endpointUri)
        {
            Content = JsonContent.Create(new NotificationProviderRequest(
                contact, message, channel))
        };

        if (!string.IsNullOrWhiteSpace(apiKey))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        using var response = await httpClient.SendAsync(
            request, HttpCompletionOption.ResponseHeadersRead, ct);

        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning(
                "{Channel} provider returned HTTP {StatusCode}",
                channel, (int)response.StatusCode);
            response.EnsureSuccessStatusCode();
        }

        logger.LogInformation("{Channel} notification accepted by provider for {Contact}",
            channel, MaskContact(contact));
    }

    private static string MaskContact(string contact)
    {
        if (string.IsNullOrWhiteSpace(contact)) return "<empty>";
        if (contact.Length <= 4) return new string('*', contact.Length);
        return new string('*', contact.Length - 4) + contact[^4..];
    }

    private sealed record NotificationProviderRequest(
        string To,
        string Message,
        string Channel);
}

public static class NotificationRegistration
{
    public static IServiceCollection AddNotifications(
        this IServiceCollection services,
        IConfiguration config)
    {
        var delay = TimeSpan.FromSeconds(
            config.GetValue("Notifications:RetryDelaySeconds", 5));

        services.AddHttpClient("notification-provider", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(
                config.GetValue("Notifications:ProviderTimeoutSeconds", 15));
        });

        foreach (var channel in new[] { "SMS", "Push" })
        {
            var capturedChannel = channel;
            services.AddSingleton<INotificationSender>(sp => new HttpNotificationSender(
                capturedChannel,
                sp.GetRequiredService<IHttpClientFactory>().CreateClient("notification-provider"),
                sp.GetRequiredService<IConfiguration>(),
                sp.GetRequiredService<ILogger<HttpNotificationSender>>()));
        }

        services.AddSingleton<PaymentEventPublisher>();
        services.AddSingleton<IPaymentEventPublisher>(
            sp => sp.GetRequiredService<PaymentEventPublisher>());
        services.AddSingleton(sp => new NotificationDispatcher(
            sp.GetServices<INotificationSender>(),
            delay,
            sp.GetRequiredService<ILogger<NotificationDispatcher>>(),
            sp.GetRequiredService<IServiceScopeFactory>()));

        if (config.GetValue<bool>("Messaging:Enabled"))
        {
            services.AddSingleton<IPaymentObserver, RabbitMqPaymentObserver>();
            services.AddHostedService<NotificationConsumer>();
        }
        else
        {
            services.AddSingleton<NotificationQueue>();
            services.AddSingleton<IPaymentObserver>(
                sp => sp.GetRequiredService<NotificationQueue>());
            services.AddHostedService<NotificationWorker>();
        }

        return services;
    }
}
