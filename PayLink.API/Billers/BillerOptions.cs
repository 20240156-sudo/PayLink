using Microsoft.Extensions.Configuration;

namespace PayLink.API.Billers;

// Numbers such as the 10 s timeout live in appsettings.json, not in code.
public class BillerEndpointOptions
{
    public string BaseUrl { get; set; } = "";       // must end with "/"
    public int TimeoutSeconds { get; set; }
}

internal static class BillerOptionsReader
{
    public static T Read<T>(IConfiguration config, string section) where T : BillerEndpointOptions, new()
    {
        var options = config.GetSection(section).Get<T>()
            ?? throw new InvalidOperationException($"Missing configuration section '{section}'");
        if (string.IsNullOrWhiteSpace(options.BaseUrl) || options.TimeoutSeconds <= 0)
            throw new InvalidOperationException($"'{section}' needs BaseUrl and TimeoutSeconds > 0");
        return options;
    }
}
