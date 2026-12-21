using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace Washabi.Server.Tests;

public sealed class WashabiServerFactory : WebApplicationFactory<Program>
{
    public const string ApiKey = "test-api-key";
    public const string ServerVersion = "20261218.230055.0.0";

    public string DataDir { get; } = Path.Combine(Path.GetTempPath(), "washabi-tests-" + Guid.NewGuid().ToString("N"));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["WASHABI_API_KEY"] = ApiKey,
                ["WASHABI_DATA_DIR"] = DataDir,
                ["WASHABI_VERSION"] = ServerVersion
            });
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        try
        {
            if (Directory.Exists(DataDir))
            {
                Directory.Delete(DataDir, recursive: true);
            }
        }
        catch
        {
            // Best effort cleanup.
        }
    }
}
