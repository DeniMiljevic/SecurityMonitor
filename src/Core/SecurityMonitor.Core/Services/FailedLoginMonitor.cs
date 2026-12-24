using Microsoft.Extensions.Logging;
using SecurityMonitor.Core.Interfaces;
using SecurityMonitor.Core.Models;

namespace SecurityMonitor.Core.Services;

public sealed class FailedLoginMonitor
{
    public const string NotRunningReason = "The failed login happened while the service was not running";

    private readonly IFailedLoginClassifier _classifier;
    private readonly FailedLoginPolicy _policy;
    private readonly IWebcamCapture _webcam;
    private readonly ILockedSessionReader _lockedSession;
    private readonly IEvidenceStorage _storage;
    private readonly INotifier _notifier;
    private readonly NotificationThrottle _throttle;
    private readonly ILogger<FailedLoginMonitor> _logger;
    private readonly DateTimeOffset _startedAt;

    public FailedLoginMonitor(
        IFailedLoginClassifier classifier,
        FailedLoginPolicy policy,
        IWebcamCapture webcam,
        ILockedSessionReader lockedSession,
        IEvidenceStorage storage,
        INotifier notifier,
        NotificationThrottle throttle,
        TimeProvider time,
        ILogger<FailedLoginMonitor> logger)
    {
        _classifier = classifier;
        _policy = policy;
        _webcam = webcam;
        _lockedSession = lockedSession;
        _storage = storage;
        _notifier = notifier;
        _throttle = throttle;
        _startedAt = time.GetUtcNow();
        _logger = logger;
    }

    public async Task<SecurityIncident?> HandleAsync(FailedLoginEvent loginEvent, CancellationToken ct = default)
    {
        if (!_classifier.IsPhysicalAttempt(loginEvent))
        {
            _logger.LogDebug("Ignored failed logon: {LoginEvent}", loginEvent);
            return null;
        }

        AuthenticationMethod method = _classifier.GetAuthenticationMethod(loginEvent);
        _logger.LogInformation("Relevant failed login detected: {Method}, user {UserName}", method, loginEvent.UserName ?? "(Unknown)");

        PolicyDecision decision = _policy.Evaluate(loginEvent);

        if (!decision.ShouldCapture)
        {
            if (decision.InCooldown)
                _logger.LogInformation("Failed login count: {Attempts}/{Threshold} (capture cooldown active)", decision.AttemptsInWindow, decision.Threshold);
            else
                _logger.LogInformation("Failed login count: {Attempts}/{Threshold}", decision.AttemptsInWindow, decision.Threshold);

            return null;
        }

        _logger.LogWarning("Failed login threshold reached ({Attempts}/{Threshold})", decision.AttemptsInWindow, decision.Threshold);

        string? lockedSessionUser = LockedSessionUserUnlessMissed(loginEvent);
        CaptureResult capture = await CaptureUnlessMissedAsync(loginEvent, ct);

        var incident = new SecurityIncident(loginEvent, method, decision.AttemptsInWindow, capture, lockedSessionUser);
        await SaveSafelyAsync(incident, ct);

        if (_throttle.ShouldNotify(loginEvent.Timestamp))
            await NotifySafelyAsync(incident, ct);
        else
            _logger.LogInformation("Notification skipped (cooldown active)");

        return incident;
    }

    private bool IsMissed(FailedLoginEvent loginEvent) => loginEvent.Timestamp < _startedAt;

    private string? LockedSessionUserUnlessMissed(FailedLoginEvent loginEvent)
    {
        if (IsMissed(loginEvent))
            return null;

        try
        {
            string? user = _lockedSession.LockedSessionUser();
            if (user is not null)
                _logger.LogInformation("Locked session on the screen: {User}", user);

            return user;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not read the locked session on the screen");
            return null;
        }
    }

    private async Task<CaptureResult> CaptureUnlessMissedAsync(FailedLoginEvent loginEvent, CancellationToken ct)
    {
        if (IsMissed(loginEvent))
        {
            _logger.LogInformation("Taking no photo: the failed login happened while the service was not running");
            return CaptureResult.Failed(NotRunningReason);
        }

        _logger.LogInformation("Attempting webcam capture");
        CaptureResult capture = await CaptureSafelyAsync(ct);

        if (capture.Success)
            _logger.LogInformation("Webcam capture succeeded");
        else
            _logger.LogWarning("Webcam capture failed: {Reason}", capture.FailureReason);

        return capture;
    }

    private async Task<CaptureResult> CaptureSafelyAsync(CancellationToken ct)
    {
        try
        {
            return await _webcam.CaptureAsync(ct);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Webcam capture threw an unexpected exception");
            return CaptureResult.Failed($"Unexpected camera error: {ex.Message}");
        }
    }

    private async Task SaveSafelyAsync(SecurityIncident incident, CancellationToken ct)
    {
        try
        {
            string folder = await _storage.SaveAsync(incident, ct);
            _logger.LogInformation("Evidence saved to {Folder}", folder);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to save evidence");
        }
    }

    private async Task NotifySafelyAsync(SecurityIncident incident, CancellationToken ct)
    {
        try
        {
            await _notifier.NotifyAsync(incident, ct);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send notification");
        }
    }
}
