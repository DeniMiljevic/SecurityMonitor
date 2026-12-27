using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SecurityMonitor.Core.Configuration;
using SecurityMonitor.Infrastructure.Data.Entities;

namespace SecurityMonitor.Infrastructure.Data.Import;

public sealed class EvidenceImporter
{
    private const string EventFileName = "event.json";

    private readonly IDbContextFactory<SecurityMonitorDbContext> _dbFactory;
    private readonly string _rootDirectory;
    private readonly ILogger<EvidenceImporter> _logger;

    public EvidenceImporter(
        IDbContextFactory<SecurityMonitorDbContext> dbFactory,
        SecurityMonitorOptions options,
        ILogger<EvidenceImporter> logger)
    {
        _dbFactory = dbFactory;
        _rootDirectory = Path.GetFullPath(Environment.ExpandEnvironmentVariables(options.EvidenceDirectory));
        _logger = logger;
    }

    public async Task ImportMissingAsync(CancellationToken ct)
    {
        if (!Directory.Exists(_rootDirectory))
            return;

        try
        {
            await using SecurityMonitorDbContext db = await _dbFactory.CreateDbContextAsync(ct);
            Dictionary<string, IncidentEntity> rows = await db.Incidents.ToDictionaryAsync(row => row.EvidenceFolder, StringComparer.OrdinalIgnoreCase, ct);

            foreach (string eventFile in Directory.EnumerateFiles(_rootDirectory, EventFileName, SearchOption.AllDirectories))
                await CatchUpAsync(db, rows, eventFile, ct);

            await db.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Could not bring the incident database up to date with the evidence folder");
        }
    }

    private async Task CatchUpAsync(
        SecurityMonitorDbContext db,
        Dictionary<string,IncidentEntity> rows,
        string eventFile,
        CancellationToken ct)
    {
        string folder = Path.GetDirectoryName(eventFile)!;
        rows.TryGetValue(folder, out IncidentEntity? row);
        if (row?.LockedSessionUser is not null)
            return;

        IncidentEntity? stored = await ReadAsync(eventFile, folder, ct);
        if (stored is null)
            return;

        if (row is null)
        {
            db.Incidents.Add(stored);
            _logger.LogInformation("Added {Folder} to the incident database", folder);
        }
        else if (stored.LockedSessionUser is not null)
        {
            row.LockedSessionUser = stored.LockedSessionUser;
            _logger.LogInformation("Added the user of the locked session to {Folder} in the incident database", folder);
        }
    }

    private async Task<IncidentEntity?> ReadAsync(string eventFile, string folder, CancellationToken ct)
    {
        try
        {
            return EvidenceFile.ToIncident(await File.ReadAllTextAsync(eventFile, ct), folder);
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Skipped {File}, because it could not be read as an incident", eventFile);
            return null;
        }
    }
}
