using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using SecurityMonitor.Infrastructure.Linux.Journal;
using SecurityMonitor.Tests.Fakes;

namespace SecurityMonitor.Tests.Infrastructure;

// Follows dotnet --version instead of journalctl: it prints one line and exits, like journalctl that stops.
public sealed class JournalFollowerTests : IDisposable
{
    private static readonly TimeSpan RestartDelay = TimeSpan.FromMilliseconds(50);

    private readonly FakeLogger<JournalFollowerTests> _logger = new();
    private readonly ConcurrentQueue<string> _lines = new();
    private JournalFollower? _follower;

    [Fact]
    public async Task Start_HandsEachLineToTheCallback()
    {
        Follow("dotnet", "--version").Start(_lines.Enqueue);

        await WaitUntilAsync(() => !_lines.IsEmpty);
        Assert.Matches(@"^\d+\.\d+", _lines.First());
    }

    [Fact]
    public async Task ProgramStops_IsStartedAgain()
    {
        Follow("dotnet", "--version").Start(_lines.Enqueue);

        await WaitUntilAsync(() => _lines.Count >= 2);
        Assert.Contains(_logger.Entries, entry => entry.Level == LogLevel.Warning && entry.Message.Contains("stopped unexpectedly"));
    }

    [Fact]
    public async Task ProgramCannotBeStarted_LogsAnErrorAndTriesAgain()
    {
        Follow("no-such-program-for-the-tests").Start(_lines.Enqueue);

        await WaitUntilAsync(() => _logger.Entries.Count(entry => entry.Level == LogLevel.Error) >= 2);
    }

    [Fact]
    public async Task CallbackThrows_IsLoggedAndTheFollowerGoesOn()
    {
        Follow("dotnet", "--version").Start(_ => throw new InvalidOperationException("Broken"));

        await WaitUntilAsync(() => _logger.Entries.Count(entry => entry.Message == "Failed to process a journal entry") >= 2);
    }

    [Fact]
    public async Task Stop_StopsFollowing()
    {
        JournalFollower follower = Follow("dotnet", "--version");
        follower.Start(_lines.Enqueue);
        await WaitUntilAsync(() => !_lines.IsEmpty);

        follower.Stop();
        await Task.Delay(RestartDelay * 4);
        int linesAfterStop = _lines.Count;
        await Task.Delay(RestartDelay * 4);

        Assert.Equal(linesAfterStop, _lines.Count);
    }

    [Fact]
    public void Stop_NotStarted_DoesNothing() =>
        Follow("dotnet", "--version").Stop();

    public void Dispose() => _follower?.Dispose();

    private JournalFollower Follow(string fileName, params string[] arguments) =>
        _follower = new JournalFollower(_logger, "test entries", fileName, arguments, RestartDelay);

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        while (!condition())
            await Task.Delay(20, timeout.Token);
    }
}