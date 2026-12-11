using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;

namespace ChefBot.Core.Tests.Fakes;

internal sealed class NoSamples : ISampleRecipeAccess
{
    public IReadOnlyList<RecipeText> All() => [];
}
