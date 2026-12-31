using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TavernBoard.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddReleaseNews : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "SteamAppId",
                table: "NewsItems",
                type: "int",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SteamAppId",
                table: "NewsItems");
        }
    }
}
