using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SecurityMonitor.Host.Linux;
using SecurityMonitor.Infrastructure.Common.Workers;
using GenericHost = Microsoft.Extensions.Hosting.Host;

namespace SecurityMonitor.Tests.LinuxHost;

public class LinuxHostCompositionTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void AllRegistrations_CanBeCreated(bool telegram, bool dualBoot)
    {
        HostApplicationBuilder builder = CreateBuilder(telegram, dualBoot);

        using IHost host = builder.Build();

        Assert.NotNull(host);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void HostedServices_CanBeCreated(bool telegram, bool dualBoot)
    {
        using IHost host = CreateBuilder(telegram, dualBoot).Build();

        Assert.NotEmpty(host.Services.GetServices<IHostedService>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DualBootWorker_IsRegisteredOnlyWithDualBoot(bool dualBoot)
    {
        HostApplicationBuilder builder = CreateBuilder(telegram: false, dualBoot);

        bool registered = builder.Services.Any(s => s.ImplementationType == typeof(DualBootWorker));

        Assert.Equal(dualBoot, registered);
    }

    [Fact]
    public void RuntimeWatchdog_IsRegistered()
    {
        HostApplicationBuilder builder = CreateBuilder(telegram: false, dualBoot: false);

        Assert.Contains(builder.Services, s => s.ImplementationType == typeof(RuntimeWatchdog));
    }

    private static HostApplicationBuilder CreateBuilder(bool telegram, bool dualBoot)
    {
        var builder = GenericHost.CreateApplicationBuilder(new HostApplicationBuilderSettings { DisableDefaults = true });

        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Telegram:Enabled"] = telegram.ToString(),
            ["Telegram:BotToken"] = "test-token",
            ["Telegram:ChatId"] = "1",
            ["DualBoot:Enabled"] = dualBoot.ToString()
        });

        builder.ConfigureContainer(new DefaultServiceProviderFactory(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        }));

        builder.Services.AddLinuxHost(builder.Configuration);
        return builder;
    }
}