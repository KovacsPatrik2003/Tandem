using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tandem.Infrastructure.Migrations
{
    /// <summary>Board columns span all projects: ranks become one dense sequence per status instead of per project.</summary>
    public partial class GlobalBoardRank : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "ix_issues_status_rank",
                table: "issues",
                columns: new[] { "status", "rank" });

            Renumber(migrationBuilder, "status");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            Renumber(migrationBuilder, "project_id, status");

            migrationBuilder.DropIndex(
                name: "ix_issues_status_rank",
                table: "issues");
        }

        /// <summary>Renumbers ranks densely from 0 within each column, keeping the current relative order.</summary>
        private static void Renumber(MigrationBuilder migrationBuilder, string partition) =>
            migrationBuilder.Sql($"""
                UPDATE issues AS i SET rank = r.new_rank
                FROM (SELECT id, ROW_NUMBER() OVER (PARTITION BY {partition} ORDER BY rank, id) - 1 AS new_rank FROM issues) AS r
                WHERE i.id = r.id AND i.rank <> r.new_rank;
                """);
    }
}
