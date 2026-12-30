using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JrpgWatchtower.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddUpcomingGameArtAndHiding : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ImageUrl",
                table: "UpcomingGames",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsHidden",
                table: "UpcomingGames",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ImageUrl",
                table: "UpcomingGames");

            migrationBuilder.DropColumn(
                name: "IsHidden",
                table: "UpcomingGames");
        }
    }
}
