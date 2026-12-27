using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SecurityMonitor.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddLockedSessionUser : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "LockedSessionUser",
                table: "Incidents",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LockedSessionUser",
                table: "Incidents");
        }
    }
}
