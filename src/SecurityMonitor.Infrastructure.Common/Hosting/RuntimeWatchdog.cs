using System.Runtime.InteropServices;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace SecurityMonitor.Infrastructure.Common.Hosting;

// A .NET update installs the new runtime and deletes the old one, even while this process still runs
// on it. What is already loaded keeps working, but anything loaded later is missing, for example the
// XML parser that reads the first failed logon. So when the runtime folder disappears, the process
// exits with an error, and the service manager (sc.exe failure, systemd Restart=on-failure, the
// agent's scheduled task) starts it again on the new runtime.
public sealed class RuntimeWatchdog : BackgroundService
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(1);

    private readonly string _runtimeDirectory;
    private readonly TimeSpan _interval;
    private readonly Action<int> _exit;
    private readonly ILogger<RuntimeWatchdog> _logger;

    public RuntimeWatchdog(ILogger<RuntimeWatchdog> logger)
        :this(RuntimeEnvironment.GetRuntimeDirectory(), CheckInterval, Environment.Exit, logger)
    {
    }

    internal RuntimeWatchdog(string runtimeDirectory, TimeSpan interval, Action<int> exit, ILogger<RuntimeWatchdog> logger)
    {
        _runtimeDirectory = runtimeDirectory;
        _interval = interval;
        _exit = exit;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(_interval);

        try
        {
            while (await timer.WaitForNextTickAsync(ct))
            {
                if (Directory.Exists(_runtimeDirectory))
                    continue;

                _logger.LogCritical(
                    "The .NET runtime this process runs on was removed ({RuntimeDirectory}), probably by an update. Exiting, so that it starts again on the new runtime", _runtimeDirectory);

                _exit(1);
                return;
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // The host is stopping.
        }
    }
}
