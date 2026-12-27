using Microsoft.Extensions.Logging;
using SecurityMonitor.Core.Models;
using SecurityMonitor.Infrastructure.Linux.Journal;
using SecurityMonitor.Tests.Fakes;

namespace SecurityMonitor.Tests.Linux.Journal;

public class LinuxLoginWatcherTests
{
    private const string LockScreenFailure = """{"SYSLOG_IDENTIFIER":"cinnamon-screensaver-pam-helper","__REALTIME_TIMESTAMP":"1791972671576615","_HOSTNAME":"test-pc","SYSLOG_FACILITY":"10","MESSAGE":"pam_unix(cinnamon-screensaver:auth): authentication failure; logname=test-user uid=1000 euid=1000 tty=:0 ruser= rhost=  user=test-user"}""";
    private const string SessionOpened = """{"__REALTIME_TIMESTAMP":"1791972671576615","_HOSTNAME":"test-pc","MESSAGE":"pam_unix(lightdm:session): session opened for user test-user(uid=1000) by (uid=0)"}""";

    // A time so far in the future that it cannot be stored, so the entry cannot be read.
    private const string UnreadableFailure = """{"__REALTIME_TIMESTAMP":"500000000000000000","MESSAGE":"pam_unix(lightdm:auth): authentication failure; tty=:0 rhost= user=test-user"}""";

    private readonly FakeJournal _journal = new();
    private readonly FakeLogger<LinuxFailedLoginWatcher> _logger = new();

    [Fact]
    public void FailedLoginWatcher_Start_StartsTheJournal()
    {
        FailedLoginWatcher().Start();

        Assert.True(_journal.IsStarted);
    }

    [Fact]
    public void FailedLoginWatcher_NotRoot_WarnsThatTheLoginScreenIsNotVisible()
    {
        FailedLoginWatcher(isRoot: false).Start();

        Assert.Contains(_logger.Entries, entry => entry.Level == LogLevel.Warning && entry.Message.StartsWith("Not running as root"));
    }

    [Fact]
    public void FailedLoginWatcher_Root_DoesNotWarn()
    {
        FailedLoginWatcher(isRoot: true).Start();

        Assert.DoesNotContain(_logger.Entries, entry => entry.Level == LogLevel.Warning);
    }

    [Fact]
    public void FailedLoginWatcher_FailedLogin_IsReported()
    {
        LinuxFailedLoginWatcher watcher = FailedLoginWatcher();
        FailedLoginEvent? reported = null;
        watcher.FailedLoginDetected += (_, e) => reported = e;
        watcher.Start();

        _journal.Write(LockScreenFailure);

        Assert.Equal("cinnamon-screensaver", Assert.IsType<LinuxFailedLoginEvent>(reported).Service);
    }

    [Fact]
    public void FailedLoginWatcher_OtherEntry_IsIgnored()
    {
        LinuxFailedLoginWatcher watcher = FailedLoginWatcher();
        bool reported = false;
        watcher.FailedLoginDetected += (_, _) => reported = true;
        watcher.Start();

        _journal.Write(SessionOpened);

        Assert.False(reported);
    }

    [Fact]
    public void FailedLoginWatcher_EntryCannotBeRead_ReportsTheError()
    {
        LinuxFailedLoginWatcher watcher = FailedLoginWatcher();
        Exception? error = null;
        watcher.ProcessingFailed += (_, e) => error = e;
        watcher.Start();

        _journal.Write(UnreadableFailure);

        Assert.NotNull(error);
        Assert.Contains(_logger.Entries, entry => entry.Level == LogLevel.Error && entry.Message == "Failed to process a journal entry");
    }

    [Fact]
    public void FailedLoginWatcher_Stop_StopsTheJournal()
    {
        LinuxFailedLoginWatcher watcher = FailedLoginWatcher();
        watcher.Start();

        watcher.Stop();

        Assert.False(_journal.IsStarted);
    }

    [Fact]
    public void FailedLoginWatcher_Dispose_DisposesTheJournal()
    {
        FailedLoginWatcher().Dispose();

        Assert.True(_journal.IsDisposed);
    }

    [Fact]
    public void SuccessfulLoginWatcher_SessionOpened_IsReported()
    {
        LinuxSuccessfulLoginWatcher watcher = SuccessfulLoginWatcher();
        SuccessfulLoginEvent? reported = null;
        watcher.SuccessfulLoginDetected += (_, e) => reported = e;
        watcher.Start();

        _journal.Write(SessionOpened);

        Assert.Equal("test-user", reported?.UserName);
    }

    [Fact]
    public void SuccessfulLoginWatcher_OtherEntry_IsIgnored()
    {
        LinuxSuccessfulLoginWatcher watcher = SuccessfulLoginWatcher();
        bool reported = false;
        watcher.SuccessfulLoginDetected += (_, _) => reported = true;
        watcher.Start();

        _journal.Write(LockScreenFailure);

        Assert.False(reported);
    }

    [Fact]
    public void SuccessfulLoginWatcher_StopAndDispose_StopAndDisposeTheJournal()
    {
        LinuxSuccessfulLoginWatcher watcher = SuccessfulLoginWatcher();
        watcher.Start();

        watcher.Stop();
        Assert.False(_journal.IsStarted);

        watcher.Dispose();
        Assert.True(_journal.IsDisposed);
    }

    private LinuxFailedLoginWatcher FailedLoginWatcher(bool isRoot = true) => new(_logger, _journal, isRoot);

    private LinuxSuccessfulLoginWatcher SuccessfulLoginWatcher() => new(new FakeLogger<LinuxSuccessfulLoginWatcher>(), _journal);
}