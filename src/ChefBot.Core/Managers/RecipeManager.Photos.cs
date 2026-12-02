using ChefBot.Contracts.Messages;
using ChefBot.Core.Recipes.Engines;
using ChefBot.Core.Recipes.Engines.Transformation;
using ChefBot.Core.Recipes.Mapping;
using ChefBot.Engines;
using ChefBot.Utilities;

namespace ChefBot.Core.Managers;

/// <content>Reading recipes from photos with an AI model.</content>
internal sealed partial class RecipeManager
{
    public async Task<RecipePhotoResponse> ReadRecipePhotoAsync(RecipePhotoRequest request, CancellationToken cancellationToken)
    {
        var photos = RecipeValidationEngine.RecipePhotos(request.Photos);
        var model = AiModels.AiModelFor(AiTask.RecipeFromPhoto, await aiSettings.GetAiAsync(cancellationToken));

        var answer = await ai.AskAsync(model, RecipePhotoPrompt.RecipePhotoQuestion(photos), cancellationToken);
        var text = RecipePhotoPrompt.ReadPhotoAnswer(answer, await WordsAsync(cancellationToken))
            .OrRuleViolation(
                "ChefBot couldn't find a recipe in that photo. Try a sharper photo with the whole recipe in view, or type it in.");
        return new RecipePhotoResponse(text.ToDraft(), model.Name);
    }
}
