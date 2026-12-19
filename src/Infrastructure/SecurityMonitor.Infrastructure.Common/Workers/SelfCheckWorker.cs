using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SecurityMonitor.Core.Interfaces;
using SecurityMonitor.Core.Services;
using SecurityMonitor.Infrastructure.Common.Hosting;

namespace SecurityMonitor.Infrastructure.Common.Workers;

// Runs the self-check at startup and every 10 minutes. A check that fails after one has passed means the
// reader broke while the process ran, as after the .NET update on 13 December, so the process exits and
// the service manager starts it again. A check that fails from the start would fail again after a
// restart, so the process stays, shows the problem and warns once an hour.
public sealed class SelfCheckWorker : BackgroundService
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan WarningCooldown = TimeSpan.FromHours(1);
    private readonly IFailedLoginSelfCheck _check;
    private readonly ProcessingHealth _health;
    private readonly INotifier _notifier;
    private readonly TimeProvider _time;
    private readonly TimeSpan _interval;
    private readonly Action<int> _exit;
    private readonly ILogger<SelfCheckWorker> _logger;
    private readonly NotificationThrottle _warnings = new(WarningCooldown);
    private bool _hasPassed;

    public SelfCheckWorker(IFailedLoginSelfCheck check, ProcessingHealth health, INotifier notifier, TimeProvider time, ILogger<SelfCheckWorker> logger)
        : this(check, health, notifier, time, CheckInterval, Environment.Exit, logger)
    {
    }

    internal SelfCheckWorker(
        IFailedLoginSelfCheck check,
        ProcessingHealth health,
        INotifier notifier,
        TimeProvider time,
        TimeSpan interval,
        Action<int> exit,
        ILogger<SelfCheckWorker> logger)
    {
        _check = check;
        _health = health;
        _notifier = notifier;
        _time = time;
        _interval = interval;
        _exit = exit;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(_interval);

        try
        {
            do
            {
                if (!await CheckAsync(ct))
                    return;
            }
            while (await timer.WaitForNextTickAsync(ct));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // The host is stopping.
        }
    }

    private async Task<bool> CheckAsync(CancellationToken ct)
    {
        try
        {
            _check.Run();
            _hasPassed = true;
            _health.ReportSuccess();
            return true;
        }
        catch (Exception ex)
        {
            _health.ReportFailure(_time.GetUtcNow(), ex);
            await WarnAsync(ex, ct);

            if (!_hasPassed)
            {
                _logger.LogError(ex, "The self-check of the failed login reader fails since the start, so a restart would not help");
                return true;
            }

            _logger.LogCritical(ex, "The self-check of the failed login reader failed after it had passed. Exiting, so that the process starts again");
            _exit(1);
            return false;
        }
    }

    private async Task WarnAsync(Exception error, CancellationToken ct)
    {
        if (!_warnings.ShouldNotify(_time.GetUtcNow()))
            return;

        try
        {
            await _notifier.NotifyWarningAsync(
                $"The failed login reader does not work, so failed logins may go unnoticed until this is fixed. {error.GetType().Name}: {error.Message}", ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Could not send the warning about the failed self-check");
        }
    }
}
