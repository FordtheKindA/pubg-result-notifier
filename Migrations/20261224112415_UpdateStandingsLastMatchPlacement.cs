using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ServicePractice.Migrations
{
    /// <inheritdoc />
    public partial class UpdateStandingsLastMatchPlacement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "LastMatchDamage",
                table: "TeamStandings",
                type: "REAL",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<int>(
                name: "LastMatchPlacement",
                table: "TeamStandings",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "LastMatchPoints",
                table: "TeamStandings",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LastMatchDamage",
                table: "TeamStandings");

            migrationBuilder.DropColumn(
                name: "LastMatchPlacement",
                table: "TeamStandings");

            migrationBuilder.DropColumn(
                name: "LastMatchPoints",
                table: "TeamStandings");
        }
    }
}
