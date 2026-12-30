using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JrpgWatchtower.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCheckedGameFacts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<bool>(
                name: "HasTownBuilding",
                table: "UpcomingGames",
                type: "bit",
                nullable: true,
                oldClrType: typeof(bool),
                oldType: "bit");

            migrationBuilder.AlterColumn<bool>(
                name: "HasRecruiting",
                table: "UpcomingGames",
                type: "bit",
                nullable: true,
                oldClrType: typeof(bool),
                oldType: "bit");

            // Until now false meant that Steam didn't say.
            migrationBuilder.Sql("""
                UPDATE UpcomingGames SET HasTownBuilding = NULL WHERE HasTownBuilding = 0;
                UPDATE UpcomingGames SET HasRecruiting = NULL WHERE HasRecruiting = 0;
                """);

            migrationBuilder.AddColumn<bool>(
                name: "IsRecruitCountSpoiler",
                table: "UpcomingGames",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsRecruitCountSpoiler",
                table: "UpcomingGames");

            migrationBuilder.AlterColumn<bool>(
                name: "HasTownBuilding",
                table: "UpcomingGames",
                type: "bit",
                nullable: false,
                defaultValue: false,
                oldClrType: typeof(bool),
                oldType: "bit",
                oldNullable: true);

            migrationBuilder.AlterColumn<bool>(
                name: "HasRecruiting",
                table: "UpcomingGames",
                type: "bit",
                nullable: false,
                defaultValue: false,
                oldClrType: typeof(bool),
                oldType: "bit",
                oldNullable: true);
        }
    }
}
