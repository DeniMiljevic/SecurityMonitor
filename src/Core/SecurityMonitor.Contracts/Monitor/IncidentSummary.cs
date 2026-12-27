namespace SecurityMonitor.Contracts.Monitor;

public sealed record IncidentSummary(
    long Id,
    DateTimeOffset TimestampUtc,
    string AuthenticationMethod,
    string? UserName,
    string? LockedSessionUser,
    string ComputerName,
    int AttemptsInWindow,
    bool CaptureSucceeded,
    string? CaptureFailureReason);
