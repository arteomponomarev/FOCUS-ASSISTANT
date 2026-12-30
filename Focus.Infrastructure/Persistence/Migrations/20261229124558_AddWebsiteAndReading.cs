using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Focus.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddWebsiteAndReading : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ScreenGazeMs",
                table: "ActivityAggregates",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Website",
                table: "ActivityAggregates",
                type: "character varying(195)",
                maxLength: 195,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ScreenGazeMs",
                table: "ActivityAggregates");

            migrationBuilder.DropColumn(
                name: "Website",
                table: "ActivityAggregates");
        }
    }
}
