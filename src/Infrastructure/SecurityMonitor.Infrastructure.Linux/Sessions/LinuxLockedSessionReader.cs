using SecurityMonitor.Core.Interfaces;

namespace SecurityMonitor.Infrastructure.Linux.Sessions;

public sealed class LinuxLockedSessionReader : ILockedSessionReader
{
    public string? LockedSessionUser() => null;
}
