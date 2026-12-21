using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using SecurityMonitor.Core.Interfaces;

namespace SecurityMonitor.Infrastructure.Windows.Sessions;

public sealed class WindowsLockedSessionReader : ILockedSessionReader
{
    private const int SessionInfoEx = 25;
    private const int SessionLocked = 0;

    // Only asks Windows about the session on the screen; the decision is in UserOf, which is tested.
    // Checked by hand: a wrong PIN on the lock screen names the signed-in user.
    [ExcludeFromCodeCoverage]
    public string? LockedSessionUser()
    {
        if (WindowsSessions.ConsoleSessionId() is not uint sessionId)
            return null;

        if (!WTSQuerySessionInformation(IntPtr.Zero, sessionId, SessionInfoEx, out IntPtr buffer, out _))
            return null;

        try
        {
            SessionInfo info = Marshal.PtrToStructure<SessionInfo>(buffer);
            return UserOf(info.Level1.SessionFlags, info.Level1.UserName);
        }
        finally
        {
            WTSFreeMemory(buffer);
        }
    }

    // Windows names the user of a session that is not locked too, but only a locked one tells whose PIN was typed.
    internal static string? UserOf(int sessionFlags, string? userName) =>
        sessionFlags == SessionLocked && !string.IsNullOrWhiteSpace(userName) ? userName : null;

    [DllImport("wtsapi32.dll", EntryPoint = "WTSQuerySessionInformationW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WTSQuerySessionInformation(IntPtr server, uint sessionId, int infoClass, out IntPtr buffer, out uint bytesReturned);

    [DllImport("wtsapi32.dll")]
    private static extern void WTSFreeMemory(IntPtr memory);

    // WTSINFOEXW: the level, then WTSINFOEX_LEVEL1_W. Only the fields up to the user name are read.
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SessionInfo
    {
        public uint Level;
        public SessionInfoLevel1 Level1;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SessionInfoLevel1
    {
        public uint SessionId;
        public int SessionState;
        public int SessionFlags;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 33)]
        public string WinStationName;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 21)]
        public string UserName;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 18)]
        public string DomainName;

        public long LogonTime;
    }
}
