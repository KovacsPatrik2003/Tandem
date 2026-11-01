using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tandem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddUserThemePreference : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Existing users follow the operating system until they pick a theme.
            migrationBuilder.AddColumn<string>(
                name: "theme",
                table: "AspNetUsers",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "System");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "theme",
                table: "AspNetUsers");
        }
    }
}
