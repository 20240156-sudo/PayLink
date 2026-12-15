using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace PayLink.API.Billers;

// Found automatically by AddBillers (see BillerRegistration.cs).
public sealed class ElectroCoModule : IBillerModule
{
    public void Register(IServiceCollection services, IConfiguration config)
    {
        var options = BillerOptionsReader.Read<BillerEndpointOptions>(config, "Billers:ElectroCo");
        services.AddHttpClient("ElectroCo", c => c.BaseAddress = new Uri(options.BaseUrl));
        services.AddSingleton<IBillerAdapter>(sp => new ElectroCoAdapter(
            sp.GetRequiredService<IHttpClientFactory>().CreateClient("ElectroCo"),
            TimeSpan.FromSeconds(options.TimeoutSeconds)));
    }
}
