using SecurityMonitor.Infrastructure.Linux.Sessions;

namespace SecurityMonitor.Tests.Linux.Sessions;

public sealed class LinuxLockedSessionReaderTests
{
    [Fact]
    public void LockedSessionUser_IsNobody() =>
        Assert.Null(new LinuxLockedSessionReader().LockedSessionUser());
}
