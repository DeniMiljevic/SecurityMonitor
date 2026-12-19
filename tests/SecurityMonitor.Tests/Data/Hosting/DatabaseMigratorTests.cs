using Microsoft.Extensions.Logging;
using SecurityMonitor.Infrastructure.Data.Hosting;
using SecurityMonitor.Infrastructure.Data.Queries;
using SecurityMonitor.Tests.Fakes;

namespace SecurityMonitor.Tests.Data.Hosting;

public class DatabaseMigratorTests
{
    private readonly FakeLogger<DatabaseMigrator> _logger = new();

    [Fact]
    public async Task StartAsync_EmptyDatabase_CreatesTheTables()
    {
        using var database = FakeDatabase.WithoutTables();

        await new DatabaseMigrator(database, _logger).StartAsync(CancellationToken.None);

        Assert.Equal(0, await new IncidentReader(database).CountAsync(CancellationToken.None));
        Assert.Contains(_logger.Entries, entry => entry.Level == LogLevel.Information && entry.Message == "Incident database is up to date");
    }

    [Fact]
    public async Task StartAsync_DatabaseCannotBeOpened_LogsAnErrorAndDoesNotThrow()
    {
        using var database = FakeDatabase.ThatThrows();

        await new DatabaseMigrator(database, _logger).StartAsync(CancellationToken.None);

        Assert.Contains(_logger.Entries, entry => entry.Level == LogLevel.Error);
    }

    [Fact]
    public async Task StartAsync_Canceled_Throws()
    {
        using var database = FakeDatabase.WithoutTables();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => new DatabaseMigrator(database, _logger).StartAsync(new CancellationToken(canceled: true)));
    }

    [Fact]
    public async Task StopAsync_DoesNothing()
    {
        using var database = FakeDatabase.WithoutTables();

        await new DatabaseMigrator(database, _logger).StopAsync(CancellationToken.None);
    }
}