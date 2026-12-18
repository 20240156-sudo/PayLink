
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PayLink.API.Reconciliation;

namespace PayLink.API.Messaging;

public static class MessagingRegistration
{
    public static IServiceCollection AddMessaging(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<RabbitMqOptions>(
            configuration.GetSection(RabbitMqOptions.SectionName));

        services.AddSingleton<RabbitMqConnection>();
        services.AddSingleton<RabbitMqBus>();

        // Retained for existing tests and in-memory compatibility.
        services.AddSingleton<ReportStore>();

        if (configuration.GetValue<bool>("Messaging:Enabled"))
        {
            services.AddHostedService<ReconciliationConsumer>(sp =>
                new ReconciliationConsumer(
                    sp.GetRequiredService<RabbitMqConnection>(),
                    sp.GetRequiredService<IServiceScopeFactory>(),
                    sp.GetRequiredService<ILogger<ReconciliationConsumer>>()));
        }

        return services;
    }
}
