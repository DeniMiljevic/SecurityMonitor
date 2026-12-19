using Microsoft.Extensions.Logging.Abstractions;
using SecurityMonitor.Agent.Windows.Notifications;
using SecurityMonitor.Agent.Windows.Pipe;
using SecurityMonitor.Contracts.Agent;
using SecurityMonitor.Tests.Agent.Windows.Fakes;

namespace SecurityMonitor.Tests.Agent.Windows.Notifications;

public sealed class AwayNotifierTests
{
    private static readonly DateTimeOffset Started = new(2026, 12, 8, 18, 0, 0, TimeSpan.Zero);
    private static readonly TimeZoneInfo UtcPlusOne = TimeZoneInfo.CreateCustomTimeZone("UTC+1", TimeSpan.FromHours(1), "UTC+1", "UTC+1");

    private readonly FakeTimeProvider _time = new() { UtcNow = Started, Zone = UtcPlusOne };
    private readonly FakeMonitorForAgent _monitor = new();
    private readonly FakeToastNotifier _toast = new();
    private readonly MonitorConnection _connection = new();
    private readonly FakeReportedUntilStore _store = new();

    public AwayNotifierTests() => _connection.Set(_monitor);

    [Fact]
    public async Task NotifyAsync_WithIncidents_ShowsWhatHappened()
    {
        _monitor.Report = new AwayReport(Incidents: 2, PhotosSaved: 1, LastUtc: Started.AddMinutes(15), LastMethod: "Pin");
        AwayNotifier notifier = CreateNotifier();
        _time.UtcNow = Started.AddHours(1);

        await notifier.NotifyAsync(CancellationToken.None);

        (string title, string text) = Assert.Single(_toast.Shown);
        Assert.Equal(AwayNotifier.Title, title);
        Assert.Equal("2 incidents, the last at 19:15 (Pin). 1 photo saved.", text);
    }

    [Fact]
    public async Task NotifyAsync_WithALastIncidentOnAnotherDay_ShowsTheDate()
    {
        _monitor.Report = new AwayReport(Incidents: 1, PhotosSaved: 0, LastUtc: Started.AddMinutes(15), LastMethod: "Password");
        AwayNotifier notifier = CreateNotifier();
        _time.UtcNow = Started.AddDays(1);

        await notifier.NotifyAsync(CancellationToken.None);

        Assert.Equal("1 incident, the last at 2026-12-08 19:15 (Password). 0 photos saved.", Assert.Single(_toast.Shown).Text);
    }

    [Fact]
    public async Task NotifyAsync_WithNoIncidents_ShowsNothing()
    {
        AwayNotifier notifier = CreateNotifier();

        await notifier.NotifyAsync(CancellationToken.None);

        Assert.Empty(_toast.Shown);
    }

    [Fact]
    public async Task NotifyAsync_TheFirstTime_AsksSinceTheAgentStarted()
    {
        AwayNotifier notifier = CreateNotifier();
        _time.UtcNow = Started.AddHours(1);

        await notifier.NotifyAsync(CancellationToken.None);

        Assert.Equal([Started], _monitor.Requests);
    }

    [Fact]
    public async Task NotifyAsync_AfterAReport_AsksSinceThatReport()
    {
        AwayNotifier notifier = CreateNotifier();
        _time.UtcNow = Started.AddHours(1);
        await notifier.NotifyAsync(CancellationToken.None);
        _time.UtcNow = Started.AddHours(2);

        await notifier.NotifyAsync(CancellationToken.None);

        Assert.Equal([Started, Started.AddHours(1)], _monitor.Requests);
    }

    [Fact]
    public async Task NotifyAsync_WhenNotConnected_AsksFromTheSameTimeLater()
    {
        AwayNotifier notifier = CreateNotifier();
        _connection.Set(null);
        _time.UtcNow = Started.AddHours(1);
        await notifier.NotifyAsync(CancellationToken.None);
        _connection.Set(_monitor);
        _time.UtcNow = Started.AddHours(2);

        await notifier.NotifyAsync(CancellationToken.None);

        Assert.Equal([Started], _monitor.Requests);
    }

    [Fact]
    public async Task NotifyAsync_WhenTheServiceFails_AsksFromTheSameTimeLater()
    {
        _monitor.Error = new IOException("Pipe is broken");
        AwayNotifier notifier = CreateNotifier();
        _time.UtcNow = Started.AddHours(1);
        await notifier.NotifyAsync(CancellationToken.None);
        _monitor.Error = null;
        _time.UtcNow = Started.AddHours(2);

        await notifier.NotifyAsync(CancellationToken.None);

        Assert.Equal([Started, Started], _monitor.Requests);
    }

    [Fact]
    public async Task NotifyAsync_WithASavedTime_AsksSinceIt()
    {
        _store.Saved = Started.AddDays(-1);
        AwayNotifier notifier = CreateNotifier();

        await notifier.NotifyAsync(CancellationToken.None);

        Assert.Equal([Started.AddDays(-1)], _monitor.Requests);
    }

    [Fact]
    public async Task NotifyAsync_AfterAnAnswer_SavesTheTime()
    {
        AwayNotifier notifier = CreateNotifier();
        _time.UtcNow = Started.AddHours(1);

        await notifier.NotifyAsync(CancellationToken.None);

        Assert.Equal(Started.AddHours(1), _store.Saved);
    }

    [Fact]
    public async Task NotifyAsync_WhenTheServiceFails_SavesNothing()
    {
        _monitor.Error = new IOException("Pipe is broken");
        AwayNotifier notifier = CreateNotifier();

        await notifier.NotifyAsync(CancellationToken.None);

        Assert.Null(_store.Saved);
    }

    private AwayNotifier CreateNotifier() => new(_connection, _toast, _store, _time, NullLogger<AwayNotifier>.Instance);
}