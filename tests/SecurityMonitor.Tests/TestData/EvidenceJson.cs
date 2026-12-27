using System.Text.Json;

namespace SecurityMonitor.Tests.TestData;

internal static class EvidenceJson
{
    public static string Write(string folder, string? lockedSessionUser)
    {
        Directory.CreateDirectory(folder);
        string json = JsonSerializer.Serialize(new
        {
            timestamp = new DateTimeOffset(2026, 12, 24, 19, 25, 36, TimeSpan.FromHours(1)),
            authenticationMethod = "Pin",
            computerName = "TEST-PC",
            attemptsInWindow = 3,
            captureSucceeded = false,
            windows = new { lockedSessionUser }
        });
        File.WriteAllText(Path.Combine(folder, "event.json"), json);
        return folder;
    }
}
