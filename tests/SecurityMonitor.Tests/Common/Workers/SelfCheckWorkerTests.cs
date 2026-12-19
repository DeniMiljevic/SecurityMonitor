using System.Collections.Concurrent;
using SecurityMonitor.Infrastructure.Common.Hosting;
using SecurityMonitor.Infrastructure.Common.Workers;
using SecurityMonitor.Tests.Fakes;

namespace SecurityMonitor.Tests.Common.Workers;

public sealed class SelfCheckWorkerTests
{
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(20);

    private readonly FakeFailedLoginSelfCheck _check = new();
    private readonly ProcessingHealth _health = new();
    private readonly FakeTimeProvider _time = new();
    private readonly ConcurrentQueue<int> _exits = new();
    private readonly FakeLogger<SelfCheckWorker> _logger = new();

    [Fact]
    public async Task CheckPasses_ShowsNoProblem()
    {
        using SelfCheckWorker worker = await StartAsync(FakeNotifier.Working());

        await WaitUntilAsync(() => _check.Runs >= 1);

        Assert.Null(_health.Problem);
        await worker.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task CheckPassesAfterAProblem_ClearsIt()
    {
        _health.ReportFailure(_time.Now, new InvalidOperationException("Broken earlier"));
        using SelfCheckWorker worker = await StartAsync(FakeNotifier.Working());

        await WaitUntilAsync(() => _health.Problem is null);

        await worker.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task CheckFailsFromTheStart_ShowsTheProblemAndWarnsButStays()
    {
        _check.Error = new InvalidDataException("Read wrongly");
        var notifier = FakeNotifier.Working();
        using SelfCheckWorker worker = await StartAsync(notifier);

        await WaitUntilAsync(() => _check.Runs >= 3);

        Assert.Equal(new ProcessingProblem(_time.Now, "InvalidDataException: Read wrongly"), _health.Problem);
        Assert.Single(notifier.Warnings);
        Assert.Empty(_exits);
        await worker.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task CheckFailsAfterItHasPassed_WarnsAndExitsWithAnError()
    {
        var notifier = FakeNotifier.Working();
        using SelfCheckWorker worker = await StartAsync(notifier);
        await WaitUntilAsync(() => _check.Runs >= 1);

        _check.Error = new FileNotFoundException("Could not load System.Xml.XDocument");

        await WaitUntilAsync(() => !_exits.IsEmpty);
        Assert.Equal([1], _exits);
        Assert.Single(notifier.Warnings);
        Assert.NotNull(_health.Problem);
        await worker.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task WarningCannotBeSent_IsLogged()
    {
        _check.Error = new InvalidDataException("Read wrongly");
        using SelfCheckWorker worker = await StartAsync(FakeNotifier.ThatThrows());

        await WaitUntilAsync(() => _logger.Entries.Any(entry => entry.Message == "Could not send the warning about the failed self-check"));

        Assert.Empty(_exits);
        await worker.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task StopAsync_EndsWithoutAnError()
    {
        using SelfCheckWorker worker = await StartAsync(FakeNotifier.Working());
        await WaitUntilAsync(() => _check.Runs >= 1);

        await worker.StopAsync(CancellationToken.None);

        Assert.True(worker.ExecuteTask?.IsCompletedSuccessfully);
    }

    private async Task<SelfCheckWorker> StartAsync(FakeNotifier notifier)
    {
        var worker = new SelfCheckWorker(_check, _health, notifier, _time, Interval, _exits.Enqueue, _logger);
        await worker.StartAsync(CancellationToken.None);
        return worker;
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        while (!condition())
            await Task.Delay(10, timeout.Token);
    }
}