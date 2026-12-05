using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace StickerParty.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "StickerAssets",
                columns: table => new
                {
                    Id = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Category = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    AssetPath = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Emoji = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    Keywords = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    IsBuiltIn = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StickerAssets", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Users",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Nickname = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "GameRooms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false),
                    HostUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    SettingsJson = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GameRooms", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GameRooms_Users_HostUserId",
                        column: x => x.HostUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Matches",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RoomId = table.Column<Guid>(type: "uuid", nullable: false),
                    Mode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    RoundCount = table.Column<int>(type: "integer", nullable: false),
                    StartedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    EndedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Matches", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Matches_GameRooms_RoomId",
                        column: x => x.RoomId,
                        principalTable: "GameRooms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "RoomPlayers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RoomId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    JoinedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsHost = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoomPlayers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RoomPlayers_GameRooms_RoomId",
                        column: x => x.RoomId,
                        principalTable: "GameRooms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_RoomPlayers_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MatchParticipants",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MatchId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Nickname = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    FinalScore = table.Column<int>(type: "integer", nullable: false),
                    Placement = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MatchParticipants", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MatchParticipants_Matches_MatchId",
                        column: x => x.MatchId,
                        principalTable: "Matches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_MatchParticipants_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MatchRounds",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MatchId = table.Column<Guid>(type: "uuid", nullable: false),
                    RoundNumber = table.Column<int>(type: "integer", nullable: false),
                    Prompt = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MatchRounds", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MatchRounds_Matches_MatchId",
                        column: x => x.MatchId,
                        principalTable: "Matches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Submissions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MatchId = table.Column<Guid>(type: "uuid", nullable: false),
                    RoundNumber = table.Column<int>(type: "integer", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CompositionJson = table.Column<string>(type: "text", nullable: false),
                    SubmittedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Submissions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Submissions_Matches_MatchId",
                        column: x => x.MatchId,
                        principalTable: "Matches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Submissions_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Votes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SubmissionId = table.Column<Guid>(type: "uuid", nullable: false),
                    VoterUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Votes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Votes_Submissions_SubmissionId",
                        column: x => x.SubmissionId,
                        principalTable: "Submissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Votes_Users_VoterUserId",
                        column: x => x.VoterUserId,
                        principalTable: "Users",
                        principalColumn: "Id");
                });

            migrationBuilder.InsertData(
                table: "StickerAssets",
                columns: new[] { "Id", "AssetPath", "Category", "Emoji", "IsBuiltIn", "Keywords", "Name" },
                values: new object[,]
                {
                    { "alien", "/stickers/alien.svg", "Faces", null, true, "ufo space martian", "Alien" },
                    { "arrow", "/stickers/arrow.svg", "Words", null, true, "point this here", "Doodle arrow" },
                    { "banana", "/stickers/banana.svg", "Food", null, true, "fruit yellow", "Banana" },
                    { "cactus", "/stickers/cactus.svg", "Nature", null, true, "plant desert spiky", "Cactus" },
                    { "cat", "/stickers/cat.svg", "Animals", null, true, "kitty pet meow", "Cat" },
                    { "cloud", "/stickers/cloud.svg", "Nature", null, true, "weather sky rain", "Cloud" },
                    { "coffee", "/stickers/coffee.svg", "Food", null, true, "cup mug morning", "Coffee" },
                    { "crown", "/stickers/crown.svg", "Party", null, true, "king queen royal winner", "Crown" },
                    { "donut", "/stickers/donut.svg", "Food", null, true, "doughnut sweet sprinkles", "Donut" },
                    { "emoji-100", null, "Emoji", "💯", true, "perfect score", "Hundred points" },
                    { "emoji-cake", null, "Emoji", "🎂", true, "birthday sweet", "Cake" },
                    { "emoji-clown", null, "Emoji", "🤡", true, "silly circus", "Clown" },
                    { "emoji-cool", null, "Emoji", "😎", true, "sunglasses cool", "Cool face" },
                    { "emoji-dog", null, "Emoji", "🐶", true, "puppy pet woof", "Dog" },
                    { "emoji-duck", null, "Emoji", "🦆", true, "bird quack", "Duck" },
                    { "emoji-eyes", null, "Emoji", "👀", true, "look see", "Eyes" },
                    { "emoji-joy", null, "Emoji", "😂", true, "laugh lol funny", "Tears of joy" },
                    { "emoji-love", null, "Emoji", "😍", true, "love crush", "Heart eyes" },
                    { "emoji-mindblown", null, "Emoji", "🤯", true, "wow explode", "Mind blown" },
                    { "emoji-party", null, "Emoji", "🥳", true, "celebrate birthday", "Party face" },
                    { "emoji-scream", null, "Emoji", "😱", true, "shock scared", "Scream" },
                    { "emoji-skull", null, "Emoji", "💀", true, "dead lol spooky", "Skull" },
                    { "emoji-sleep", null, "Emoji", "😴", true, "tired zzz", "Sleeping" },
                    { "emoji-taco", null, "Emoji", "🌮", true, "food mexican", "Taco" },
                    { "emoji-tada", null, "Emoji", "🎉", true, "celebrate confetti", "Party popper" },
                    { "emoji-thinking", null, "Emoji", "🤔", true, "hmm think", "Thinking" },
                    { "emoji-thumbsup", null, "Emoji", "👍", true, "ok yes good", "Thumbs up" },
                    { "emoji-unicorn", null, "Emoji", "🦄", true, "magic fantasy", "Unicorn" },
                    { "emoji-upside", null, "Emoji", "🙃", true, "silly sarcasm", "Upside down" },
                    { "eyes", "/stickers/eyes.svg", "Faces", null, true, "look stare watch", "Googly eyes" },
                    { "fire", "/stickers/fire.svg", "Nature", null, true, "hot flame lit", "Fire" },
                    { "flower", "/stickers/flower.svg", "Nature", null, true, "plant spring daisy", "Flower" },
                    { "frog", "/stickers/frog.svg", "Animals", null, true, "toad green ribbit", "Frog" },
                    { "ghost", "/stickers/ghost.svg", "Faces", null, true, "boo spooky halloween", "Ghost" },
                    { "heart", "/stickers/heart.svg", "Party", null, true, "love like cute", "Heart" },
                    { "ice-cream", "/stickers/ice-cream.svg", "Food", null, true, "cone sweet summer", "Ice cream" },
                    { "lightning", "/stickers/lightning.svg", "Nature", null, true, "zap power storm", "Lightning" },
                    { "lol", "/stickers/lol.svg", "Words", null, true, "laugh funny", "LOL" },
                    { "music", "/stickers/music.svg", "Party", null, true, "song sing dance", "Music notes" },
                    { "omg", "/stickers/omg.svg", "Words", null, true, "shock surprise", "OMG" },
                    { "pizza", "/stickers/pizza.svg", "Food", null, true, "slice cheese italian", "Pizza" },
                    { "rainbow", "/stickers/rainbow.svg", "Nature", null, true, "colour sky pride", "Rainbow" },
                    { "rocket", "/stickers/rocket.svg", "Party", null, true, "space launch fast", "Rocket" },
                    { "smiley", "/stickers/smiley.svg", "Faces", null, true, "happy smile face", "Smiley" },
                    { "speech", "/stickers/speech.svg", "Words", null, true, "say talk comic", "Speech bubble" },
                    { "star", "/stickers/star.svg", "Party", null, true, "gold shine favourite", "Star" },
                    { "sun", "/stickers/sun.svg", "Nature", null, true, "summer weather smile", "Happy sun" },
                    { "sunglasses", "/stickers/sunglasses.svg", "Party", null, true, "cool deal with it", "Sunglasses" },
                    { "trophy", "/stickers/trophy.svg", "Party", null, true, "win cup champion", "Trophy" },
                    { "wow", "/stickers/wow.svg", "Words", null, true, "amazing burst comic", "WOW!" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_GameRooms_Code",
                table: "GameRooms",
                column: "Code");

            migrationBuilder.CreateIndex(
                name: "IX_GameRooms_HostUserId",
                table: "GameRooms",
                column: "HostUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Matches_RoomId_EndedAt",
                table: "Matches",
                columns: new[] { "RoomId", "EndedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_MatchParticipants_MatchId_UserId",
                table: "MatchParticipants",
                columns: new[] { "MatchId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MatchParticipants_UserId",
                table: "MatchParticipants",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_MatchRounds_MatchId_RoundNumber",
                table: "MatchRounds",
                columns: new[] { "MatchId", "RoundNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RoomPlayers_RoomId_UserId",
                table: "RoomPlayers",
                columns: new[] { "RoomId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RoomPlayers_UserId",
                table: "RoomPlayers",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_StickerAssets_Category",
                table: "StickerAssets",
                column: "Category");

            migrationBuilder.CreateIndex(
                name: "IX_Submissions_MatchId_RoundNumber",
                table: "Submissions",
                columns: new[] { "MatchId", "RoundNumber" });

            migrationBuilder.CreateIndex(
                name: "IX_Submissions_UserId",
                table: "Submissions",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_Votes_SubmissionId_VoterUserId",
                table: "Votes",
                columns: new[] { "SubmissionId", "VoterUserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Votes_VoterUserId",
                table: "Votes",
                column: "VoterUserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MatchParticipants");

            migrationBuilder.DropTable(
                name: "MatchRounds");

            migrationBuilder.DropTable(
                name: "RoomPlayers");

            migrationBuilder.DropTable(
                name: "StickerAssets");

            migrationBuilder.DropTable(
                name: "Votes");

            migrationBuilder.DropTable(
                name: "Submissions");

            migrationBuilder.DropTable(
                name: "Matches");

            migrationBuilder.DropTable(
                name: "GameRooms");

            migrationBuilder.DropTable(
                name: "Users");
        }
    }
}
