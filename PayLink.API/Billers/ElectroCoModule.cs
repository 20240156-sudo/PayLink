using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace PayLink.API.Billers;

public sealed class ElectroCoOptions : BillerEndpointOptions
{
    public string SigningSecret { get; set; } = "";   // v2: requests must be signed
}

public sealed class ElectroCoModule : IBillerModule
{
    public void Register(IServiceCollection services, IConfiguration config)
    {
        var options = BillerOptionsReader.Read<ElectroCoOptions>(config, "Billers:ElectroCo");
        if (string.IsNullOrWhiteSpace(options.SigningSecret))
            throw new InvalidOperationException("'Billers:ElectroCo' needs SigningSecret (API v2)");

        services.AddHttpClient("ElectroCo", c => c.BaseAddress = new Uri(options.BaseUrl));
        services.AddSingleton<IBillerAdapter>(sp => new ElectroCoAdapter(
            sp.GetRequiredService<IHttpClientFactory>().CreateClient("ElectroCo"),
            TimeSpan.FromSeconds(options.TimeoutSeconds),
            options.SigningSecret));
    }
}
