using SecurityMonitor.Infrastructure.Windows.WindowsEventLog;

namespace SecurityMonitor.Tests.Windows.WindowsEventLog;

public sealed class SecurityLogPositionTests
{
    [Fact]
    public void QueryFor_FindsTheFailedLogonWithTheRecordNumber() =>
    Assert.Equal("*[System[(EventID=4625) and (EventRecordID=18234)]]", SecurityLogPosition.QueryFor(18234));

    [Fact]
    public void Choose_FirstStart_StartsAfterTheNewest() =>
        Assert.Equal((500L, false), SecurityLogPosition.Choose(saved: null, newest: 500));

    [Fact]
    public void Choose_FirstStartWithoutFailedLogons_StartsAtTheBeginning() =>
        Assert.Equal((0L, false), SecurityLogPosition.Choose(saved: null, newest: null));

    [Fact]
    public void Choose_SavedPosition_GoesOnAfterIt() =>
        Assert.Equal((480L, false), SecurityLogPosition.Choose(saved: "480", newest: 500));

    [Theory]
    [InlineData("900", 500L)]
    [InlineData("480", null)]
    public void Choose_LogClearedSince_ReadsTheWholeLog(string saved, long? newest) =>
        Assert.Equal((0L, true), SecurityLogPosition.Choose(saved, newest));

    [Theory]
    [InlineData("")]
    [InlineData("-5")]
    [InlineData("s=1;i=10")]
    public void Choose_SavedValueIsNotARecordNumber_StartsAfterTheNewest(string saved) =>
        Assert.Equal((500L, false), SecurityLogPosition.Choose(saved, newest: 500));
}