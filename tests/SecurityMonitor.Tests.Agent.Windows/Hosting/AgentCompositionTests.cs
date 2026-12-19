using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SecurityMonitor.Agent.Windows;
using SecurityMonitor.Agent.Windows.Workers;
using SecurityMonitor.Infrastructure.Common.Workers;
using GenericHost = Microsoft.Extensions.Hosting.Host;

namespace SecurityMonitor.Tests.Agent.Windows.Hosting;

public class AgentCompositionTests
{
    [Fact]
    public void AllHostedServices_CanBeCreated()
    {
        HostApplicationBuilder builder = GenericHost.CreateApplicationBuilder(new HostApplicationBuilderSettings { DisableDefaults = true });
        builder.Services.AddAgent(builder.Configuration);

        using IHost host = builder.Build();

        Assert.Contains(host.Services.GetServices<IHostedService>(), service => service is SessionWatcher);
        Assert.Contains(host.Services.GetServices<IHostedService>(), service => service is RuntimeWatchdog);
    }
}