using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StickerParty.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCommunityChallenge : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ChallengeEntries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Day = table.Column<DateOnly>(type: "date", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Nickname = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Avatar = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    CompositionJson = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChallengeEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ChallengeEntries_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ChallengeLikes",
                columns: table => new
                {
                    EntryId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChallengeLikes", x => new { x.EntryId, x.UserId });
                    table.ForeignKey(
                        name: "FK_ChallengeLikes_ChallengeEntries_EntryId",
                        column: x => x.EntryId,
                        principalTable: "ChallengeEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ChallengeLikes_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_ChallengeEntries_Day_UserId",
                table: "ChallengeEntries",
                columns: new[] { "Day", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ChallengeEntries_UserId",
                table: "ChallengeEntries",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_ChallengeLikes_UserId",
                table: "ChallengeLikes",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ChallengeLikes");

            migrationBuilder.DropTable(
                name: "ChallengeEntries");
        }
    }
}
