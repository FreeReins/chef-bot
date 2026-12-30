using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ChefBot.ResourceAccess.Persistence.Migrations
{
    /// <inheritdoc />
    internal partial class AddMoreFeatures : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Achievements",
                table: "FeatureSettings",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "AiTools",
                table: "FeatureSettings",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "CalendarFeed",
                table: "FeatureSettings",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "Cookbooks",
                table: "FeatureSettings",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "Notifications",
                table: "FeatureSettings",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "RecipeFeeds",
                table: "FeatureSettings",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "RecipeHealth",
                table: "FeatureSettings",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "ReviewAfterCooking",
                table: "FeatureSettings",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "ToDoApps",
                table: "FeatureSettings",
                type: "boolean",
                nullable: false,
                defaultValue: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Achievements",
                table: "FeatureSettings");

            migrationBuilder.DropColumn(
                name: "AiTools",
                table: "FeatureSettings");

            migrationBuilder.DropColumn(
                name: "CalendarFeed",
                table: "FeatureSettings");

            migrationBuilder.DropColumn(
                name: "Cookbooks",
                table: "FeatureSettings");

            migrationBuilder.DropColumn(
                name: "Notifications",
                table: "FeatureSettings");

            migrationBuilder.DropColumn(
                name: "RecipeFeeds",
                table: "FeatureSettings");

            migrationBuilder.DropColumn(
                name: "RecipeHealth",
                table: "FeatureSettings");

            migrationBuilder.DropColumn(
                name: "ReviewAfterCooking",
                table: "FeatureSettings");

            migrationBuilder.DropColumn(
                name: "ToDoApps",
                table: "FeatureSettings");
        }
    }
}
