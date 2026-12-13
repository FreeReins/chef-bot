using ChefBot.Contracts;
using ChefBot.Contracts.Messages;
using ChefBot.Contracts.Services;
using Wolverine.Attributes;

namespace ChefBot.Api.Messaging;

/// <summary>
/// Reads a recipe's web page again for the photo it is missing. A page that is gone, can't be read or has no photo is
/// expected now and then: it is logged and the recipe keeps no photo.
/// </summary>
[StickyHandler(MessageQueues.Images)]
public static class FetchRecipePhotoHandler
{
    public static async Task Handle(FetchRecipePhoto command, IRecipeImportManager imports, ILogger<FetchRecipePhoto> logger, CancellationToken cancellationToken)
    {
        try
        {
            var problem = await imports.FetchPhotoAsync(command, cancellationToken);
            if (problem is not null)
            {
                logger.LogWarning("No photo found for recipe {RecipeId}: {Problem}", command.RecipeId, problem);
            }
        }
        catch (RecipeSourceException exception)
        {
            logger.LogWarning("No photo found for recipe {RecipeId}: {Problem}", command.RecipeId, exception.Message);
        }
        catch (RuleViolationException exception)
        {
            logger.LogWarning("No photo found for recipe {RecipeId}: {Problem}", command.RecipeId, exception.Message);
        }
    }
}
