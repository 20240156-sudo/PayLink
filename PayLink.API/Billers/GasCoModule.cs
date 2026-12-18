using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace PayLink.API.Billers;

public sealed class GasCoModule : IBillerModule
{
    public void Register(IServiceCollection services, IConfiguration config)
    {
        if (!config.GetSection("Billers:GasCo").Exists())
            return;

        var options = BillerOptionsReader.Read<BillerEndpointOptions>(config, "Billers:GasCo");
        services.AddHttpClient("GasCo", c => c.BaseAddress = new Uri(options.BaseUrl));
        services.AddSingleton<IBillerAdapter>(sp => new GasCoAdapter(
            sp.GetRequiredService<IHttpClientFactory>().CreateClient("GasCo"),
            TimeSpan.FromSeconds(options.TimeoutSeconds)));
    }
}
