using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ChefBot.ResourceAccess.Persistence.Migrations
{
    /// <inheritdoc />
    internal partial class AddIngredientSections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Section",
                table: "RecipeIngredients",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Section",
                table: "RecipeIngredients");
        }
    }
}
