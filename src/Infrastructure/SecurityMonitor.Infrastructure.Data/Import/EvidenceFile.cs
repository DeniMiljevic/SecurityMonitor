using System.Text.Json;
using SecurityMonitor.Infrastructure.Data.Entities;

namespace SecurityMonitor.Infrastructure.Data.Import;

internal static class EvidenceFile
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true
    };

    public static IncidentEntity ToIncident(string json, string evidenceFolder)
    {
        StoredEvidence evidence = JsonSerializer.Deserialize<StoredEvidence>(json, JsonOptions)
            ?? throw new JsonException("The evidence file holds null instead of an incident.");

        return new IncidentEntity
        {
            TimestampUtc = evidence.TimeStamp.UtcDateTime,
            AuthenticationMethod = evidence.AuthenticationMethod,
            UserName = evidence.UserName,
            LockedSessionUser = evidence.Windows?.LockedSessionUser,
            ComputerName = evidence.ComputerName,
            AttemptsInWindow = evidence.AttemptsInWindow,
            CaptureSucceeded = evidence.CaptureSucceeded,
            CaptureFailureReason = evidence.CaptureFailureReason,
            EvidenceFolder = evidenceFolder
        };
    }

    private sealed record StoredEvidence
    {
        public required DateTimeOffset TimeStamp { get; init; }
        public required string AuthenticationMethod { get; init; }
        public string? UserName { get; init; }
        public required string ComputerName { get; init; }
        public required int AttemptsInWindow { get; init; }
        public required bool CaptureSucceeded { get; init; }
        public string? CaptureFailureReason { get; init; }
        public StoredWindowsDetails? Windows { get; init; }
    }

    private sealed record StoredWindowsDetails
    {
        public string? LockedSessionUser { get; init; }
    }
}
