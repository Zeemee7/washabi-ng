using System.Reflection;

namespace Washabi.Server;

public sealed class WashabiOptions
{
    public required string ApiKey { get; init; }
    public required string DataDir { get; init; }
    public required string Version { get; init; }

    public static WashabiOptions FromConfiguration(IConfiguration configuration)
    {
        var apiKey = configuration["WASHABI_API_KEY"] ?? configuration["Washabi:ApiKey"];
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException(
                "WASHABI_API_KEY must be configured. It is required to authenticate Playnite synchronization requests.");
        }

        var dataDir = configuration["WASHABI_DATA_DIR"] ?? configuration["Washabi:DataDir"] ?? "./data";
        var version = configuration["WASHABI_VERSION"] ?? configuration["Washabi:Version"];
        if (string.IsNullOrWhiteSpace(version))
        {
            version = typeof(WashabiOptions).Assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            if (!string.IsNullOrWhiteSpace(version))
            {
                var plusIndex = version.IndexOf('+');
                if (plusIndex >= 0)
                {
                    version = version[..plusIndex];
                }
            }
        }

        return new WashabiOptions
        {
            ApiKey = apiKey.Trim(),
            DataDir = Path.GetFullPath(dataDir),
            Version = string.IsNullOrWhiteSpace(version) ? "dev" : version.Trim()
        };
    }
}
