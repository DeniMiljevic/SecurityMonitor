using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SecurityMonitor.Infrastructure.Data.Hosting;
using SecurityMonitor.Infrastructure.Data.Queries;
using SecurityMonitor.Tests.Fakes;
using GenericHost = Microsoft.Extensions.Hosting.Host;

namespace SecurityMonitor.Tests.Data.Hosting;

public class DatabaseMigratorTests
{
    private readonly FakeLogger<DatabaseMigrator> _logger = new();

    [Fact]
    public async Task StartingAsync_EmptyDatabase_CreatesTheTables()
    {
        using var database = FakeDatabase.WithoutTables();

        await new DatabaseMigrator(database, _logger).StartingAsync(CancellationToken.None);

        Assert.Equal(0, await new IncidentReader(database).CountAsync(CancellationToken.None));
        Assert.Contains(_logger.Entries, entry => entry.Level == LogLevel.Information && entry.Message == "Incident database is up to date");
    }

    [Fact]
    public async Task StartingAsync_DatabaseCannotBeOpened_LogsAnErrorAndDoesNotThrow()
    {
        using var database = FakeDatabase.ThatThrows();

        await new DatabaseMigrator(database, _logger).StartingAsync(CancellationToken.None);

        Assert.Contains(_logger.Entries, entry => entry.Level == LogLevel.Error);
    }

    [Fact]
    public async Task StartingAsync_Canceled_Throws()
    {
        using var database = FakeDatabase.WithoutTables();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => new DatabaseMigrator(database, _logger).StartingAsync(new CancellationToken(canceled: true)));
    }

    [Fact]
    public async Task OtherLifecycleSteps_DoNothing()
    {
        using var database = FakeDatabase.ThatThrows();
        var migrator = new DatabaseMigrator(database, _logger);

        await migrator.StartAsync(CancellationToken.None);
        await migrator.StartedAsync(CancellationToken.None);
        await migrator.StoppingAsync(CancellationToken.None);
        await migrator.StopAsync(CancellationToken.None);
        await migrator.StoppedAsync(CancellationToken.None);

        Assert.Empty(_logger.Entries);
    }

    [Fact]
    public async Task Host_PreparesTheDatabaseBeforeServicesRegisteredEarlierStart()
    {
        using var database = FakeDatabase.WithoutTables();
        var probe = new DatabaseProbe(database);
        HostApplicationBuilder builder = GenericHost.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Services.AddSingleton<IHostedService>(probe);
        builder.Services.AddSingleton<IHostedService>(new DatabaseMigrator(database, _logger));
        using IHost host = builder.Build();

        await host.StartAsync();
        await host.StopAsync();

        Assert.Equal(0, probe.IncidentsSeen);
    }

    private sealed class DatabaseProbe : IHostedService
    {
        private readonly FakeDatabase _database;

        public DatabaseProbe(FakeDatabase database)
        {
            _database = database;
        }

        public int? IncidentsSeen { get; private set; }

        public async Task StartAsync(CancellationToken ct) => IncidentsSeen = await new IncidentReader(_database).CountAsync(ct);

        public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
    }
}