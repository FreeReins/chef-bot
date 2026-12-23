using ChefBot.Contracts.Services;
using ChefBot.Recipes.Engines;
using ChefBot.Recipes.Engines.Contracts;
using ChefBot.Recipes.Engines.Transformation;
using ChefBot.Recipes.Engines.Transformation.Sites;
using ChefBot.Recipes.Managers;
using Microsoft.Extensions.DependencyInjection;

namespace ChefBot.Recipes;

/// <summary>
/// Wires up <see cref="IRecipeManager"/>, <see cref="IRecipeImportManager"/>, <see cref="IRecipeSuggestionManager"/>,
/// <see cref="IJournalManager"/>, <see cref="IRecipeFeedManager"/> and the engines, recipe file formats, recipe page
/// readers and recipe feed readers behind them.
/// </summary>
public static class RecipesRegistration
{
    public static IServiceCollection AddRecipes(this IServiceCollection services)
    {
        // Recipe file formats, chosen by file name ending and then by the first one that recognises the file.
        // Add a line here for each new kind of file; put specific formats before general ones like JsonRecipeFormat.
        services.AddSingleton<IRecipeFileFormat, MealieBackupFormat>();
        services.AddSingleton<IRecipeFileFormat, JsonRecipeFormat>();
        // Recipe page readers, chosen by the first that handles the page's address. Add a line here for each site
        // reader in Engines/Transformation/Sites/, before SchemaOrgPage, which reads any site.
        services.AddSingleton<SchemaRecipe>();
        services.AddSingleton<IRecipePageReader, BonAppetitPage>();
        services.AddSingleton<IRecipePageReader, SchemaOrgPage>();
        // Recipe feed readers, chosen the same way. Add a line here for each site's feed reader in
        // Engines/Transformation/Sites/, before StandardFeed, which reads any RSS or Atom feed.
        services.AddSingleton<IRecipeFeedReader, StandardFeed>();
        services.AddSingleton<RecipeFeedEngine>();
        services.AddSingleton<TransformationEngine>();
        services.AddSingleton<HistoryEngine>();
        services.AddSingleton<AchievementEngine>();
        services.AddSingleton<RecipeHealthEngine>();
        services.AddSingleton<RecipePhotoEngine>();
        // Reads through the accessors, so it lives per request.
        services.AddScoped<RecipeValidationEngine>();
        services.AddScoped<JournalValidationEngine>();

        // One per request or message, sharing one database transaction.
        services.AddScoped<IRecipeManager, RecipeManager>();
        services.AddScoped<IRecipeImportManager, RecipeImportManager>();
        services.AddScoped<IRecipeSuggestionManager, RecipeSuggestionManager>();
        services.AddScoped<IJournalManager, JournalManager>();
        services.AddScoped<IRecipeFeedManager, RecipeFeedManager>();
        return services;
    }
}
