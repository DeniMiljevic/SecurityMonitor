using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SecurityMonitor.Core.Configuration;
using SecurityMonitor.Core.Models;
using SecurityMonitor.Core.Services;
using SecurityMonitor.Host.Linux;
using SecurityMonitor.Infrastructure.Common.Notifications;
using SecurityMonitor.Tests.Fakes;

namespace SecurityMonitor.Tests.LinuxHost;

public class DualBootWorkerTests
{
    private readonly FakeSuccessfulLoginWatcher _watcher = new();
    private readonly FakeBootSwitcher _switcher = new(BootSwitchResult.Rebooting());
    private readonly FakeLogger<BootConfigurationMonitor> _bootLogger = new();

    [Fact]
    public async Task StartAsync_StartsTheWatcherAndChecksTheBootConfiguration()
    {
        using DualBootWorker worker = await StartWorkerAsync();

        await WaitUntilAsync(() => _bootLogger.Entries.Any(
            entry => entry.Level == LogLevel.Information && entry.Message.StartsWith("Boot configuration OK")));
        Assert.True(_watcher.HasListeners);
        await worker.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task WindowsUserLogsIn_SwitchesToWindows()
    {
        using DualBootWorker worker = await StartWorkerAsync();

        _watcher.Raise(new SuccessfulLoginEvent
        {
            Timestamp = DateTimeOffset.Now,
            UserName = "test-user",
            UserId = 1000,
            Service = "lightdm",
            ComputerName = "test-pc"
        });

        await WaitUntilAsync(() => _switcher.Calls == 1);
        await worker.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task StopAsync_StopsTheWatcherAndStopsListening()
    {
        using DualBootWorker worker = await StartWorkerAsync();

        await worker.StopAsync(CancellationToken.None);

        Assert.False(_watcher.IsStarted);
        Assert.False(_watcher.HasListeners);
    }

    private async Task<DualBootWorker> StartWorkerAsync()
    {
        var worker = new DualBootWorker(
            _watcher,
            new DualBootMonitor(
                new DualBootPolicy(new DualBootOptions { Enabled = true, SwitchToWindowsUsers = ["test-user"] }),
                _switcher,
                NullLogger<DualBootMonitor>.Instance),
            new BootConfigurationMonitor(new FakeBootConfigurationCheck(), new NullNotifier(), _bootLogger),
            NullLogger<DualBootWorker>.Instance);

        await worker.StartAsync(CancellationToken.None);
        await WaitUntilAsync(() => _watcher.IsStarted);
        return worker;
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        while (!condition())
            await Task.Delay(20, timeout.Token);
    }
}