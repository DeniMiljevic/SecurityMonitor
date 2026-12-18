namespace SecurityMonitor.Contracts.Monitor;

public sealed record MonitorProblem(DateTimeOffset SinceUtc, string Error);