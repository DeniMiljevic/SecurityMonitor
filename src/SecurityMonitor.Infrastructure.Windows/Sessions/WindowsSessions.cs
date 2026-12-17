using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace SecurityMonitor.Infrastructure.Windows.Sessions;

public static class WindowsSessions
{
    private const uint NoSession = 0xFFFFFFFF;

    // Only asks Windows which session is on the screen.
    [ExcludeFromCodeCoverage]
    public static uint? ConsoleSessionId()
    {
        uint sessionId = WTSGetActiveConsoleSessionId();

        return sessionId == NoSession ? null : sessionId;
    }

    public static uint ClientSessionId(NamedPipeServerStream pipe)
    {
        if (!GetNamedPipeClientSessionId(pipe.SafePipeHandle, out uint sessionId))
            throw new Win32Exception(Marshal.GetLastWin32Error());

        return sessionId;
    }

    [DllImport("kernel32.dll")]
    private static extern uint WTSGetActiveConsoleSessionId();

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetNamedPipeClientSessionId(SafePipeHandle pipe, out uint clientSessionId);
}
