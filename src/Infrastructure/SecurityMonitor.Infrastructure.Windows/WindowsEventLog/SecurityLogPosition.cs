using System.Globalization;

namespace SecurityMonitor.Infrastructure.Windows.WindowsEventLog;

// Which failed logons the watcher reads first, by their record number in the Security log (EventRecordID),
// so the ones written while the service was not running are read when it starts again.
internal static class SecurityLogPosition
{
    // Finds the failed logon with the given record number. Only a one-off query may filter on EventRecordID: a watcher
    // with it in its query never gets new entries (tried by hand on 20 December).
    public static string QueryFor(long recordId) =>
        string.Create(CultureInfo.InvariantCulture, $"*[System[(EventID=4625) and (EventRecordID={recordId})]]");

    // saved: the record number of the last failed logon read before, if any.
    // newest: the record number of the newest failed logon in the log now, if any.
    public static (long After, bool LogWasCleared) Choose(string? saved, long? newest)
    {
        if (!long.TryParse(saved, NumberStyles.None, CultureInfo.InvariantCulture, out long last))
            return (newest ?? 0, false);

        // Record numbers only grow, so a saved number above the newest one means the log was cleared since.
        if (newest is not long newestRecord || last > newestRecord)
            return (0, true);

        return (last, false);
    }
}
