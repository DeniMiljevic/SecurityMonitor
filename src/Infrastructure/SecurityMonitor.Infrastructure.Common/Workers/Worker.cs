using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SecurityMonitor.Core.Interfaces;
using SecurityMonitor.Core.Models;
using SecurityMonitor.Core.Services;
using SecurityMonitor.Infrastructure.Common.Hosting;

namespace SecurityMonitor.Infrastructure.Common.Workers;

public sealed class Worker : BackgroundService
{
    private static readonly TimeSpan WarningCooldown = TimeSpan.FromHours(1);
    private readonly IFailedLoginWatcher _watcher;
    private readonly FailedLoginMonitor _monitor;
    private readonly INotifier _notifier;
    private readonly TimeProvider _time;
    private readonly ProcessingHealth _health;
    private readonly ILogger<Worker> _logger;
    private readonly NotificationThrottle _warnings = new(WarningCooldown);
    private CancellationToken _ct;

    public Worker(IFailedLoginWatcher watcher, FailedLoginMonitor monitor, INotifier notifier, ProcessingHealth health, TimeProvider time, ILogger<Worker> logger)
    {
        _watcher = watcher;
        _monitor = monitor;
        _notifier = notifier;
        _health = health;
        _time = time;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        _ct = ct;

        _watcher.FailedLoginDetected += OnFailedLoginDetected;
        _watcher.ProcessingFailed += OnProcessingFailed;
        _watcher.Start();

        try
        {
            await Task.Delay(Timeout.Infinite, ct);
        }
        catch (OperationCanceledException)
        {
            // The host is shutting down.
        }
        finally
        {
            _watcher.FailedLoginDetected -= OnFailedLoginDetected;
            _watcher.ProcessingFailed -= OnProcessingFailed;
            _watcher.Stop();
        }
    }

    private void OnFailedLoginDetected(object? sender, FailedLoginEvent e)
    {
        _health.ReportSuccess();
        _ = HandleSafelyAsync(e);
    }

    private void OnProcessingFailed(object? sender, Exception error)
    {
        _health.ReportFailure(_time.GetUtcNow(), error);
        _ = WarnSafelyAsync(error);
    }

    private async Task HandleSafelyAsync(FailedLoginEvent e)
    {
        try
        {
            await _monitor.HandleAsync(e, _ct);
        }
        catch (OperationCanceledException)
        {
            // The host is shutting down.
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error while handling a failed login");
        }
    }

    private async Task WarnSafelyAsync(Exception error)
    {
        if (!_warnings.ShouldNotify(_time.GetUtcNow()))
            return;

        try
        {
            await _notifier.NotifyWarningAsync(
                $"A failed login could not be processed, so failed logins may go unnoticed until this is fixed. {error.GetType().Name}: {error.Message}", _ct);
        }
        catch (OperationCanceledException)
        {
            // The host is shutting down.
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Could not send the warning about a failed login that was not processed");
        }
    }
}