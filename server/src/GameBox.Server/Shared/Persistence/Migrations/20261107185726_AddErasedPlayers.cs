using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameBox.Server.Shared.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddErasedPlayers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "erased_players",
                columns: table => new
                {
                    player_id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    erased_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_erased_players", x => x.player_id);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "erased_players");
        }
    }
}
