using Microsoft.Extensions.Configuration;
using Serilog;
using Serilog.Core;

namespace SecurityMonitor.Tests.Infrastructure;

public class ConsoleThemesTests
{
    // The same text as in both appsettings.json files; renaming the class breaks the logging only at startup.
    private const string ThemeInTheSettings = "SecurityMonitor.Infrastructure.Common.Logging.ConsoleThemes::Levels, SecurityMonitor.Infrastructure.Common";

    [Fact]
    public void Levels_CanBeNamedInTheSettings()
    {
        IConfiguration config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Serilog:WriteTo:0:Name"] = "Console",
                ["Serilog:WriteTo:0:Args:theme"] = ThemeInTheSettings
            })
            .Build();

        using Logger logger = new LoggerConfiguration().ReadFrom.Configuration(config).CreateLogger();
    }
}