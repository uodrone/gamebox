using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameBox.Server.Shared.Persistence.Migrations
{
    /// <summary>Владелец ника — гость (браузер), первым записавший под ним результат. У прежних записей пусто: ник закрепит первый, кто его улучшит.</summary>
    public partial class AddNickScoreOwner : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "owner_id",
                table: "nick_scores",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "owner_id",
                table: "nick_scores");
        }
    }
}
