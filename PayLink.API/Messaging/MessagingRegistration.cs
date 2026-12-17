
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
        services.AddSingleton<ReportStore>();

        if (configuration.GetValue<bool>("Messaging:Enabled"))
            services.AddHostedService<ReconciliationConsumer>();

        return services;
    }
}
