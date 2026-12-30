using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JrpgWatchtower.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPartySize : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "HasRecruiting",
                table: "UpcomingGames",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "PartySize",
                table: "UpcomingGames",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RecruitCount",
                table: "UpcomingGames",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "HasRecruiting",
                table: "UpcomingGames");

            migrationBuilder.DropColumn(
                name: "PartySize",
                table: "UpcomingGames");

            migrationBuilder.DropColumn(
                name: "RecruitCount",
                table: "UpcomingGames");
        }
    }
}
