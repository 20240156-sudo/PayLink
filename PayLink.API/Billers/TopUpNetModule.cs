using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace PayLink.API.Billers;

public sealed class TopUpNetOptions : BillerEndpointOptions
{
    public string CallbackUrl { get; set; } = "";   // our public callback URL that TopUpNet calls
}

public sealed class TopUpNetModule : IBillerModule
{
    public void Register(IServiceCollection services, IConfiguration config)
    {
        var options = BillerOptionsReader.Read<TopUpNetOptions>(config, "Billers:TopUpNet");
        if (string.IsNullOrWhiteSpace(options.CallbackUrl))
            throw new InvalidOperationException("'Billers:TopUpNet' needs CallbackUrl");

        services.AddHttpClient("TopUpNet", c => c.BaseAddress = new Uri(options.BaseUrl));
        services.AddSingleton<IBillerAdapter>(sp => new TopUpNetAdapter(
            sp.GetRequiredService<IHttpClientFactory>().CreateClient("TopUpNet"),
            TimeSpan.FromSeconds(options.TimeoutSeconds),
            options.CallbackUrl));
        services.AddSingleton<IBillerCallbackLog, InMemoryBillerCallbackLog>();
        services.AddSingleton<TopUpNetCallbackHandler>();
    }
}
