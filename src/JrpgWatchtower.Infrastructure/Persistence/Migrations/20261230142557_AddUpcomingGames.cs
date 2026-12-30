using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JrpgWatchtower.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddUpcomingGames : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "UpcomingGames",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SteamAppId = table.Column<int>(type: "int", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Summary = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    ReleaseDate = table.Column<DateOnly>(type: "date", nullable: true),
                    ReleasePrecision = table.Column<int>(type: "int", nullable: false),
                    PreviousReleaseDate = table.Column<DateOnly>(type: "date", nullable: true),
                    PreviousReleasePrecision = table.Column<int>(type: "int", nullable: false),
                    ReleaseChangedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    IsEarlyAccess = table.Column<bool>(type: "bit", nullable: false),
                    Combat = table.Column<int>(type: "int", nullable: false),
                    HasParty = table.Column<bool>(type: "bit", nullable: false),
                    PartyQuote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    HasTownBuilding = table.Column<bool>(type: "bit", nullable: false),
                    TownBuildingQuote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Players = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UpcomingGames", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_UpcomingGames_SteamAppId",
                table: "UpcomingGames",
                column: "SteamAppId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "UpcomingGames");
        }
    }
}
