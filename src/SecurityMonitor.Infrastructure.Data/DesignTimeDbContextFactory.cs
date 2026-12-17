using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace SecurityMonitor.Infrastructure.Data;

// Only used by the dotnet ef tool when a migration is created.
[ExcludeFromCodeCoverage]
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<SecurityMonitorDbContext>
{
    public SecurityMonitorDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<SecurityMonitorDbContext>()
            .UseSqlite("Data Source=design-time.db")
            .Options);
}
