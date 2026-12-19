using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SecurityMonitor.Infrastructure.Common.Workers;
using SecurityMonitor.Tests.Api.Fakes;

namespace SecurityMonitor.Tests.Api.Hosting;

public sealed class ApiCompositionTests
{
    [Fact]
    public void RuntimeWatchdog_IsRegistered()
    {
        using var api = new FakeApi();

        Assert.Contains(api.Services.GetServices<IHostedService>(), service => service is RuntimeWatchdog);
    }
}