using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameBox.Server.Shared.Persistence.Migrations
{
    /// <summary>
    /// Отдельная версия SnowCraft: таблицы лидеров аккаунтов, логи соло-прогонов и учёт удалённых аккаунтов
    /// больше не нужны — остаются история матчей и рекорды по нику.
    /// </summary>
    public partial class RemovePlatformTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "erased_players");

            migrationBuilder.DropTable(
                name: "leaderboard_entries");

            migrationBuilder.DropTable(
                name: "input_logs");

            migrationBuilder.DropTable(
                name: "players");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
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

            migrationBuilder.CreateTable(
                name: "input_logs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    game = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    mode = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    player_id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    seed = table.Column<long>(type: "bigint", nullable: false),
                    end_tick = table.Column<int>(type: "integer", nullable: false),
                    game_version = table.Column<int>(type: "integer", nullable: false),
                    entries = table.Column<int>(type: "integer", nullable: false),
                    claimed_score = table.Column<int>(type: "integer", nullable: false),
                    log = table.Column<byte[]>(type: "bytea", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_input_logs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "players",
                columns: table => new
                {
                    player_id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    nick = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_players", x => x.player_id);
                });

            migrationBuilder.CreateTable(
                name: "leaderboard_entries",
                columns: table => new
                {
                    game = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    mode = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    season = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    player_id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    value = table.Column<long>(type: "bigint", nullable: false),
                    achieved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    log_id = table.Column<Guid>(type: "uuid", nullable: true),
                    match_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_leaderboard_entries", x => new { x.game, x.mode, x.season, x.player_id });
                    table.ForeignKey(
                        name: "fk_leaderboard_entries_input_logs_log_id",
                        column: x => x.log_id,
                        principalTable: "input_logs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_leaderboard_entries_matches_match_id",
                        column: x => x.match_id,
                        principalTable: "matches",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_leaderboard_entries_players_player_id",
                        column: x => x.player_id,
                        principalTable: "players",
                        principalColumn: "player_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_input_logs_player_id_created_at",
                table: "input_logs",
                columns: new[] { "player_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_leaderboard_entries_log_id",
                table: "leaderboard_entries",
                column: "log_id");

            migrationBuilder.CreateIndex(
                name: "ix_leaderboard_entries_match_id",
                table: "leaderboard_entries",
                column: "match_id");

            migrationBuilder.CreateIndex(
                name: "ix_leaderboard_entries_player_id",
                table: "leaderboard_entries",
                column: "player_id");

            migrationBuilder.CreateIndex(
                name: "ix_leaderboard_rank",
                table: "leaderboard_entries",
                columns: new[] { "game", "mode", "season", "value", "achieved_at" },
                descending: new[] { false, false, false, true, false });
        }
    }
}
