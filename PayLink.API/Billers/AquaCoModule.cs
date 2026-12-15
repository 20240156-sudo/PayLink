using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace PayLink.API.Billers;

public sealed class AquaCoModule : IBillerModule
{
    public void Register(IServiceCollection services, IConfiguration config)
    {
        var options = BillerOptionsReader.Read<BillerEndpointOptions>(config, "Billers:AquaCo");
        services.AddHttpClient("AquaCo", c => c.BaseAddress = new Uri(options.BaseUrl));
        services.AddSingleton<IBillerAdapter>(sp => new AquaCoAdapter(
            sp.GetRequiredService<IHttpClientFactory>().CreateClient("AquaCo"),
            TimeSpan.FromSeconds(options.TimeoutSeconds)));
    }
}
