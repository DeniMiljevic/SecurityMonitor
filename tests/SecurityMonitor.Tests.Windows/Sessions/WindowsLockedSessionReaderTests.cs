using SecurityMonitor.Infrastructure.Windows.Sessions;

namespace SecurityMonitor.Tests.Windows.Sessions;

public sealed class WindowsLockedSessionReaderTests
{
    private const int Locked = 0;
    private const int Unlocked = 1;
    private const int Unknown = -1;

    [Fact]
    public void UserOf_LockedSession_IsItsUser() =>
        Assert.Equal(" test-user", WindowsLockedSessionReader.UserOf(Locked, " test-user"));

    [Theory]
    [InlineData(Unlocked)]
    [InlineData(Unknown)]
    public void UserOf_SessionThatIsNotLocked_IsNobody(int sessionFlags) =>
        Assert.Null(WindowsLockedSessionReader.UserOf(sessionFlags, " test-user"));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void UserOf_LockedSessionWithoutAUser_IsNobody(string? userName) =>
        Assert.Null(WindowsLockedSessionReader.UserOf(Locked, userName));
}