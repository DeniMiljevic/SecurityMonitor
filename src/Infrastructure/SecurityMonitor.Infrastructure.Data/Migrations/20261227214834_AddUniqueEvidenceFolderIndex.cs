using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SecurityMonitor.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddUniqueEvidenceFolderIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Incidents_EvidenceFolder",
                table: "Incidents",
                column: "EvidenceFolder",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Incidents_EvidenceFolder",
                table: "Incidents");
        }
    }
}
