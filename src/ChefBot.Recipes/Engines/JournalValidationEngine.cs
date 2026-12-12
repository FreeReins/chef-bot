using ChefBot.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;
using ChefBot.Utilities;

namespace ChefBot.Recipes.Engines;

/// <summary>
/// Checks on the people who cook and review, and on their reviews of recipes.
/// </summary>
internal sealed class JournalValidationEngine(IAccountAccess accounts)
{
    public const int MaxReviewNotesLength = 2000;

    public async Task<UserAccount> UserAsync(Guid id, CancellationToken cancellationToken) =>
        (await accounts.FindUserAsync(id, cancellationToken)).OrNotFound("That account no longer exists.");

    /// <summary>The stars and notes of a review, with the notes trimmed and blank notes made null.</summary>
    public (int Stars, string? Notes) Review(RecipeReviewRequest request)
    {
        Rule.Require(request.Stars is not (< 1 or > 5), "Choose from 1 to 5 stars.");

        var notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        Rule.Require(
            notes is not { Length: > MaxReviewNotesLength },
            $"Review notes can be up to {MaxReviewNotesLength} characters. Shorten them and save again.");

        return (request.Stars, notes);
    }

    /// <summary>The review, when it is one of that recipe's.</summary>
    public RecipeReview ReviewOf(RecipeReview? review, Recipe recipe)
    {
        Rule.Found(review is not null && review.RecipeId == recipe.Id, $"That review of {recipe.Name} no longer exists.");
        return review;
    }

    /// <summary>Checks that a person may change a review: it is their own, or they may change anyone's.</summary>
    public void MayChange(RecipeReview review, Guid userId, bool mayChangeAnyone = false)
    {
        Rule.Allowed(review.UserId == userId || mayChangeAnyone, "You can only change your own reviews.");
    }
}
