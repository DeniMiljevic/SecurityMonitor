using System.Text.Json;

namespace SecurityMonitor.Infrastructure.Linux.Journal;

internal sealed class JournalPosition
{
    private string? _cursor;

    public IReadOnlyList<string> JournalctlArguments() =>
        _cursor is null
        ? ["--follow", "--lines=0", "--output=json", "SYSLOG_FACILITY=10"]
        : ["--follow", $"--after-cursor={_cursor}", "--output=json", "SYSLOG_FACILITY=10"];

    public void Remember(string jsonLine) => _cursor = ReadCursor(jsonLine) ?? _cursor;

    public bool ForgetIfRefused(int exitCode, bool printedEntries)
    {
        if (_cursor is null || exitCode == 0 || printedEntries)
            return false;

        _cursor = null;
        return true;
    }

    private static string? ReadCursor(string jsonLine)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(jsonLine);
            JsonElement entry = document.RootElement;

            return entry.ValueKind == JsonValueKind.Object && entry.TryGetProperty("__CURSOR", out JsonElement cursor) && cursor.ValueKind == JsonValueKind.String
                ? cursor.GetString()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
