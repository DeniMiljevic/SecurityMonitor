using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SecurityMonitor.Infrastructure.Data.Import;

namespace SecurityMonitor.Infrastructure.Data.Hosting;

public sealed class DatabaseMigrator : IHostedLifecycleService
{
    private readonly IDbContextFactory<SecurityMonitorDbContext> _dbFactory;
    private readonly EvidenceImporter _importer;
    private readonly ILogger<DatabaseMigrator> _logger;

    public DatabaseMigrator(
        IDbContextFactory<SecurityMonitorDbContext> dbFactory,
        EvidenceImporter importer,
        ILogger<DatabaseMigrator> logger)
    {
        _dbFactory = dbFactory;
        _importer = importer;
        _logger = logger;
    }

    public async Task StartingAsync(CancellationToken ct)
    {
        if (await MigrateAsync(ct))
            await _importer.ImportMissingAsync(ct);
    }

    private async Task<bool> MigrateAsync(CancellationToken ct)
    {
        try
        {
            await using SecurityMonitorDbContext db = await _dbFactory.CreateDbContextAsync(ct);
            await db.Database.MigrateAsync(ct);
            _logger.LogInformation("Incident database is up to date");
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Could not create or update the incident database. Evidence is still saved as files");
            return false;
        }
    }

    public Task StartAsync(CancellationToken ct) => Task.CompletedTask;
    public Task StartedAsync(CancellationToken ct) => Task.CompletedTask;
    public Task StoppingAsync(CancellationToken ct) => Task.CompletedTask;
    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
    public Task StoppedAsync(CancellationToken ct) => Task.CompletedTask;
}
