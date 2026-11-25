using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameBox.Server.Shared.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddNickScores : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "nick_scores",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    game = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    season = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    nick_key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    nick = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    value = table.Column<long>(type: "bigint", nullable: false),
                    round = table.Column<int>(type: "integer", nullable: false),
                    achieved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    hidden = table.Column<bool>(type: "boolean", nullable: false),
                    hidden_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_nick_scores", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_nick_scores_rank",
                table: "nick_scores",
                columns: new[] { "game", "season", "hidden", "value", "achieved_at" },
                descending: new[] { false, false, false, true, false });

            migrationBuilder.CreateIndex(
                name: "ux_nick_scores_nick",
                table: "nick_scores",
                columns: new[] { "game", "season", "nick_key" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "nick_scores");
        }
    }
}
