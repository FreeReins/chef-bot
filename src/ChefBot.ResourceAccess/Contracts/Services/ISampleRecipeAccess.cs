using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.ResourceAccess.Contracts.Services;

/// <summary>The starter recipes offered by the setup wizard.</summary>
public interface ISampleRecipeAccess
{
    IReadOnlyList<RecipeText> All();
}
