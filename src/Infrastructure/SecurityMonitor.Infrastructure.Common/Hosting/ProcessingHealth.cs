namespace SecurityMonitor.Infrastructure.Common.Hosting;

public sealed class ProcessingHealth
{
    private readonly Lock _lock = new();
    private ProcessingProblem? _problem;

    public ProcessingProblem? Problem
    {
        get
        {
            lock (_lock)
                return _problem;
        }
    }

    public void ReportSuccess()
    {
        lock (_lock)
            _problem = null;
    }

    public void ReportFailure(DateTimeOffset atUtc, Exception error)
    {
        lock (_lock)
            _problem = new ProcessingProblem(_problem?.SinceUtc ?? atUtc, $"{error.GetType().Name}: {error.Message}");
    }
}
