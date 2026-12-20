using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Focus.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAccountAppearance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ThemeAccent",
                table: "UserPreferences",
                type: "character varying(7)",
                maxLength: 7,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ThemeBackground",
                table: "UserPreferences",
                type: "character varying(7)",
                maxLength: 7,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ThemeMode",
                table: "UserPreferences",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "ThemeRevision",
                table: "UserPreferences",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "ThemeSurface",
                table: "UserPreferences",
                type: "character varying(7)",
                maxLength: 7,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ThemeText",
                table: "UserPreferences",
                type: "character varying(7)",
                maxLength: 7,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ThemeAccent",
                table: "UserPreferences");

            migrationBuilder.DropColumn(
                name: "ThemeBackground",
                table: "UserPreferences");

            migrationBuilder.DropColumn(
                name: "ThemeMode",
                table: "UserPreferences");

            migrationBuilder.DropColumn(
                name: "ThemeRevision",
                table: "UserPreferences");

            migrationBuilder.DropColumn(
                name: "ThemeSurface",
                table: "UserPreferences");

            migrationBuilder.DropColumn(
                name: "ThemeText",
                table: "UserPreferences");
        }
    }
}
