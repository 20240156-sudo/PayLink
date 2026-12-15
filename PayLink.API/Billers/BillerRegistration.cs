using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace PayLink.API.Billers;

public static class BillerRegistration
{
    public static IServiceCollection AddBillers(this IServiceCollection services, IConfiguration config)
    {
        var moduleTypes = typeof(IBillerModule).Assembly.GetTypes()
            .Where(t => typeof(IBillerModule).IsAssignableFrom(t) && t is { IsAbstract: false, IsInterface: false });
        foreach (var type in moduleTypes)
            ((IBillerModule)Activator.CreateInstance(type)!).Register(services, config);

        var offsets = config.GetSection("Billers:Retry:OffsetsMinutes").Get<int[]>()
            ?? throw new InvalidOperationException("Missing 'Billers:Retry:OffsetsMinutes'");

        services.AddSingleton<BillerAdapterFactory>();
        services.AddSingleton(new UnknownPaymentRetryRunner(offsets.Select(m => TimeSpan.FromMinutes(m))));
        services.TryAddSingleton<IBillerOutcomeSink, LoggingBillerOutcomeSink>();
        services.TryAddSingleton<IPaymentLookup, AcceptAllPaymentLookup>();
        return services;
    }
}
