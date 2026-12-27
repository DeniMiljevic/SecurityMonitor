using Microsoft.EntityFrameworkCore;
using SecurityMonitor.Infrastructure.Data.Entities;

namespace SecurityMonitor.Infrastructure.Data;

public sealed class SecurityMonitorDbContext : DbContext
{
    public SecurityMonitorDbContext(DbContextOptions<SecurityMonitorDbContext> options) : base(options) { }

    public DbSet<IncidentEntity> Incidents => Set<IncidentEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<IncidentEntity>(incident =>
        {
            incident.ToTable("Incidents");
            incident.HasIndex(i => i.TimestampUtc);
            incident.HasIndex(i => i.EvidenceFolder).IsUnique();
        });
}
