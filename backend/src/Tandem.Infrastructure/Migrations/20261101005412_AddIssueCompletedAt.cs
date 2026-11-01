using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tandem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddIssueCompletedAt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "completed_at",
                table: "issues",
                type: "timestamp with time zone",
                nullable: true);

            // Done issues completed when they last moved into Done; ones created as Done have no such history entry.
            migrationBuilder.Sql("""
                UPDATE issues AS i
                SET completed_at = COALESCE(
                    (SELECT max(h.changed_at)
                     FROM issue_history AS h
                     WHERE h.issue_id = i.id AND h.field = 'Status' AND h.new_value = 'Done'),
                    i.created_at)
                WHERE i.status = 'Done';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "completed_at",
                table: "issues");
        }
    }
}
