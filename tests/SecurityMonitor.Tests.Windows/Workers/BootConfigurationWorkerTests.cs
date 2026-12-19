using Microsoft.Extensions.Logging;
using SecurityMonitor.Core.Services;
using SecurityMonitor.Host.Windows.Workers;
using SecurityMonitor.Infrastructure.Common.Notifications;
using SecurityMonitor.Tests.Windows.Fakes;

namespace SecurityMonitor.Tests.Windows.Workers;

public sealed class BootConfigurationWorkerTests
{
    private readonly FakeLogger<BootConfigurationMonitor> _logger = new();

    [Fact]
    public async Task BootConfigurationIsFine_IsLogged()
    {
        using BootConfigurationWorker worker = CreateWorker(FakeBootConfigurationCheck.Fine());

        await worker.StartAsync(CancellationToken.None);

        await WaitUntilAsync(() => _logger.Entries.Any(
            entry => entry.Level == LogLevel.Information && entry.Message == "Boot configuration OK: the fake boot configuration is fine"));
        await worker.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task HostStopsDuringTheCheck_EndsWithoutAnError()
    {
        var check = FakeBootConfigurationCheck.ThatWaits();
        using BootConfigurationWorker worker = CreateWorker(check);
        await worker.StartAsync(CancellationToken.None);
        await WaitUntilAsync(() => check.IsChecking);

        await worker.StopAsync(CancellationToken.None);

        Assert.True(worker.ExecuteTask?.IsCompletedSuccessfully);
    }

    private BootConfigurationWorker CreateWorker(FakeBootConfigurationCheck check) =>
        new(new BootConfigurationMonitor(check, new NullNotifier(), _logger));

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        while (!condition())
            await Task.Delay(20, timeout.Token);
    }
}