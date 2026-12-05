namespace SecurityMonitor.Api.Monitor;

public sealed class MonitorReachability
{
    private readonly ILogger<MonitorReachability> _logger;
    private int _unreachable;

    public MonitorReachability(ILogger<MonitorReachability> logger) => _logger = logger;

    public void ReportFailure(Exception ex)
    {
        if (Interlocked.Exchange(ref _unreachable, 1) == 0)
            _logger.LogWarning(ex, "The monitoring service could not be reached");
        else
            _logger.LogDebug("The monitoring service is still unreachable: {Error}", ex.Message);
    }

    public void ReportSuccess()
    {
        if (Interlocked.Exchange(ref _unreachable, 0) == 1)
            _logger.LogInformation("The monitoring service can be reached again");
    }
}
