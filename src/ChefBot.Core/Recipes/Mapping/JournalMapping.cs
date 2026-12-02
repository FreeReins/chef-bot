using ChefBot.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.Core.Recipes.Mapping;

/// <summary>
/// Turns reviews, ratings and achievements into responses.
/// </summary>
internal static class JournalMapping
{
    /// <summary>A recipe's reviews as a rating: their average, to one decimal place.</summary>
    public static RecipeRating ToRating(this ReviewTally tally) =>
        new(Math.Round((decimal)tally.TotalStars / tally.Count, 1, MidpointRounding.AwayFromZero), tally.Count);

    public static RecipeReviewResponse ToResponse(this RecipeReview review) => new(
        review.Id, review.UserId, review.ReviewerName, review.Stars, review.Notes, review.CreatedAt, review.UpdatedAt is not null);

    public static AchievementUnlockResponse ToResponse(this AchievementUnlock unlock) =>
        new(unlock.Id, unlock.Kind, unlock.Tier, unlock.EarnedAt);
}
