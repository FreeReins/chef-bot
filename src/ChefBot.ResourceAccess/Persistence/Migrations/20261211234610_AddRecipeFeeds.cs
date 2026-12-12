using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ChefBot.ResourceAccess.Persistence.Migrations
{
    /// <inheritdoc />
    internal partial class AddRecipeFeeds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "RecipeFeeds",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Url = table.Column<string>(type: "text", nullable: false),
                    Title = table.Column<string>(type: "text", nullable: true),
                    AddedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CheckedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    LastResult = table.Column<string>(type: "text", nullable: true),
                    DueAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecipeFeeds", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "StagedRecipes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FeedId = table.Column<Guid>(type: "uuid", nullable: false),
                    PageUrl = table.Column<string>(type: "text", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Recipe = table.Column<string>(type: "jsonb", nullable: true),
                    FoundAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StagedRecipes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StagedRecipes_RecipeFeeds_FeedId",
                        column: x => x.FeedId,
                        principalTable: "RecipeFeeds",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RecipeFeeds_Url",
                table: "RecipeFeeds",
                column: "Url",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StagedRecipes_FeedId_PageUrl",
                table: "StagedRecipes",
                columns: new[] { "FeedId", "PageUrl" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StagedRecipes_Status",
                table: "StagedRecipes",
                column: "Status");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StagedRecipes");

            migrationBuilder.DropTable(
                name: "RecipeFeeds");
        }
    }
}
