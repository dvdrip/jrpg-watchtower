using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JrpgWatchtower.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddReleasedGames : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsReleased",
                table: "UpcomingGames",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<double>(
                name: "Match",
                table: "UpcomingGames",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ReviewCount",
                table: "UpcomingGames",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ReviewPercent",
                table: "UpcomingGames",
                type: "int",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsReleased",
                table: "UpcomingGames");

            migrationBuilder.DropColumn(
                name: "Match",
                table: "UpcomingGames");

            migrationBuilder.DropColumn(
                name: "ReviewCount",
                table: "UpcomingGames");

            migrationBuilder.DropColumn(
                name: "ReviewPercent",
                table: "UpcomingGames");
        }
    }
}
