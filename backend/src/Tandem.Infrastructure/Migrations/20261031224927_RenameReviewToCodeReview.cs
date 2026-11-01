using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tandem.Infrastructure.Migrations
{
    /// <summary>Data-only: the <c>Review</c> status became <c>CodeReview</c> (statuses are stored as strings).</summary>
    public partial class RenameReviewToCodeReview : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) => RenameStatus(migrationBuilder, "Review", "CodeReview");

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) => RenameStatus(migrationBuilder, "CodeReview", "Review");

        private static void RenameStatus(MigrationBuilder migrationBuilder, string from, string to)
        {
            migrationBuilder.Sql($"UPDATE issues SET status = '{to}' WHERE status = '{from}';");
            migrationBuilder.Sql($"UPDATE issue_history SET old_value = '{to}' WHERE field = 'Status' AND old_value = '{from}';");
            migrationBuilder.Sql($"UPDATE issue_history SET new_value = '{to}' WHERE field = 'Status' AND new_value = '{from}';");
        }
    }
}
