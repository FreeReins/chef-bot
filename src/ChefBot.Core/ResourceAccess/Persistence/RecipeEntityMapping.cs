using ChefBot.Core.ResourceAccess.Contracts.Messages;

namespace ChefBot.Core.ResourceAccess.Persistence;

/// <summary>
/// Copies RecipeEntity to and from Recipe. Hand-written because each ingredient and image row needs the recipe's
/// id, and lists them in <c>Position</c> order; the rows themselves are mapped by their generated mappings.
/// </summary>
internal static class RecipeEntityMapping
{
    public static Recipe ToContract(this RecipeEntity entity) => new()
    {
        Id = entity.Id,
        Name = entity.Name,
        Servings = entity.Servings,
        Course = entity.Course,
        IsSlowCooker = entity.IsSlowCooker,
        IsArchived = entity.IsArchived,
        UpdatedAt = entity.UpdatedAt,
        Description = entity.Description,
        Instructions = [.. entity.Instructions],
        PrepMinutes = entity.PrepMinutes,
        CookMinutes = entity.CookMinutes,
        TotalMinutes = entity.TotalMinutes,
        SourceUrl = entity.SourceUrl,
        Author = entity.Author,
        YieldText = entity.YieldText,
        Notes = entity.Notes,
        Tags = [.. entity.Tags],
        CookbookIds = [.. entity.CookbookIds],
        Ingredients = entity.Ingredients.OrderBy(i => i.Position).Select(i => i.ToContract()).ToList(),
        Images = entity.Images.OrderBy(i => i.Position).Select(i => i.ToContract()).ToList(),
    };

    public static RecipeEntity ToEntity(this Recipe recipe) => new()
    {
        Id = recipe.Id,
        Name = recipe.Name,
        Servings = recipe.Servings,
        Course = recipe.Course,
        IsSlowCooker = recipe.IsSlowCooker,
        IsArchived = recipe.IsArchived,
        UpdatedAt = recipe.UpdatedAt,
        Description = recipe.Description,
        Instructions = [.. recipe.Instructions],
        PrepMinutes = recipe.PrepMinutes,
        CookMinutes = recipe.CookMinutes,
        TotalMinutes = recipe.TotalMinutes,
        SourceUrl = recipe.SourceUrl,
        Author = recipe.Author,
        YieldText = recipe.YieldText,
        Notes = recipe.Notes,
        Tags = [.. recipe.Tags],
        CookbookIds = [.. recipe.CookbookIds],
        Ingredients = recipe.Ingredients.Select(i => InRecipe(i.ToEntity(), recipe.Id)).ToList(),
        Images = recipe.Images.Select(i => InRecipe(i.ToEntity(), recipe.Id)).ToList(),
    };

    private static RecipeIngredientEntity InRecipe(RecipeIngredientEntity ingredient, Guid recipeId)
    {
        ingredient.RecipeId = recipeId;
        return ingredient;
    }

    private static RecipeImageEntity InRecipe(RecipeImageEntity image, Guid recipeId)
    {
        image.RecipeId = recipeId;
        return image;
    }
}
