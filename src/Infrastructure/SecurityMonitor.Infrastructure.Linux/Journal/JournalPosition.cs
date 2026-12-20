using System.Text.Json;

namespace SecurityMonitor.Infrastructure.Linux.Journal;

// Where in the journal the last entry was. journalctl started again goes on after it instead of from now,
// so the entries written while journalctl was not running are not missed.
internal sealed class JournalPosition
{
    private string? _cursor;

    // A cursor saved by an earlier run, so a restarted service goes on after the last entry it read.
    public JournalPosition(string? cursor = null) => _cursor = cursor;

    public IReadOnlyList<string> JournalctlArguments() =>
        _cursor is null
            ? ["--follow", "--lines=0", "--output=json", "SYSLOG_FACILITY=10"]
            : ["--follow", $"--after-cursor={_cursor}", "--output=json", "SYSLOG_FACILITY=10"];

    // Returns the line's cursor, or null when the line has none and the last cursor stays.
    public string? Remember(string jsonLine)
    {
        string? cursor = ReadCursor(jsonLine);
        if (cursor is not null)
            _cursor = cursor;

        return cursor;
    }

    // journalctl stops at once with an error when it cannot use the cursor; without this it would get the same cursor forever.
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
