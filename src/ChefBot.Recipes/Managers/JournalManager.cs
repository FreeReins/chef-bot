using ChefBot.Contracts;
using ChefBot.Contracts.Messages;
using ChefBot.Contracts.Services;
using ChefBot.Recipes.Engines;
using ChefBot.Recipes.Mapping;
using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;
using ChefBot.Utilities;

namespace ChefBot.Recipes.Managers;

/// <inheritdoc cref="IJournalManager"/>
/// <remarks>
/// Kitchen achievements are worked out from what is already kept. What was reached is saved once
/// (<see cref="CheckAchievementsAsync"/>, after each change that can earn something), so each new tier is announced
/// once, to everyone, on any device. The food history is written from the events that make it. Each event carries
/// what its moment remembers, so a moment written late is the same as one written at once. Recording the same event
/// again adds nothing: other moments remember the message they came from, and a cook follows the meal's status as it
/// is now, so a cook and its undo give the right history whichever arrives first.
/// </remarks>
internal sealed class JournalManager(
    IRecipeAccess recipes,
    IHistoryAccess history,
    IFavouriteAccess favourites,
    IReviewAccess reviews,
    IAchievementAccess unlocks,
    IAccountAccess accounts,
    IPlanAccess plans,
    IFeatureSettingsAccess featureSettings,
    IMessageAccess messages,
    HistoryEngine storyteller,
    AchievementEngine achievements,
    JournalValidationEngine journalValidation,
    RecipeValidationEngine recipeValidation,
    TimeProvider clock) : IJournalManager
{
    public async Task<RecipeSummaryResponse> AddFavouriteAsync(Guid id, Guid userId, CancellationToken cancellationToken)
    {
        var recipe = await ActiveAsync(id, cancellationToken);
        var user = await journalValidation.UserAsync(userId, cancellationToken);
        var favourite = await favourites.FindAsync(recipe.Id, user.Id, cancellationToken);
        if (favourite is null)
        {
            await favourites.AddAsync(
                new RecipeFavourite { RecipeId = recipe.Id, UserId = user.Id, CreatedAt = clock.GetUtcNow() }, cancellationToken);
            await messages.CommitAsync(cancellationToken, new RecipeFavourited(recipe.Id, user.Id));
        }

        return await SummaryAsync(recipe, cancellationToken);
    }

    public async Task<RecipeSummaryResponse> RemoveFavouriteAsync(Guid id, Guid userId, CancellationToken cancellationToken)
    {
        var recipe = await ActiveAsync(id, cancellationToken);
        var favourite = await favourites.FindAsync(recipe.Id, userId, cancellationToken);
        if (favourite is not null)
        {
            await favourites.RemoveAsync(favourite.Id, cancellationToken);
            await messages.CommitAsync(cancellationToken, new RecipeUnfavourited(recipe.Id, userId));
        }

        return await SummaryAsync(recipe, cancellationToken);
    }

    public async Task<HistoryResponse> GetHistoryAsync(HistoryRequest request, CancellationToken cancellationToken) =>
        storyteller.Tell(
            await history.ListAsync(cancellationToken),
            await reviews.ListAllAsync(cancellationToken),
            await recipes.ListAllPlainAsync(cancellationToken),
            request,
            clock.LocalTimeZone);

    public async Task RecordHistoryAsync(IKitchenMoment moment, Guid sourceId, CancellationToken cancellationToken)
    {
        var changed = moment switch
        {
            MealCooked cooked => await RecordCookingAsync(cooked.PlanId, cooked.MealId, cooked, sourceId, cancellationToken),
            MealUncooked uncooked => await RecordCookingAsync(uncooked.PlanId, uncooked.MealId, null, sourceId, cancellationToken),
            _ when await history.HasSourceAsync(sourceId, cancellationToken) => false,
            ShoppingDone haul => await AddMomentAsync(
                new FoodMoment { Kind = FoodMomentKind.Haul, OccurredOn = haul.OccurredOn, OccurredAt = haul.OccurredAt, Count = haul.Count },
                sourceId,
                cancellationToken),
            RecipesAdded added => await RecordRecipesAsync(FoodMomentKind.RecipeAdded, added.RecipeIds, added.OccurredOn, added.OccurredAt, sourceId, cancellationToken),
            RecipeArchived archived => await RecordRecipesAsync(FoodMomentKind.RecipeRetired, [archived.RecipeId], archived.OccurredOn, archived.OccurredAt, sourceId, cancellationToken),
            MemberJoined joined => await AddMomentAsync(
                new FoodMoment { Kind = FoodMomentKind.PersonJoined, OccurredOn = joined.OccurredOn, OccurredAt = joined.OccurredAt, Title = joined.DisplayName },
                sourceId,
                cancellationToken),
            KitchenOpened opened => await AddMomentAsync(
                new FoodMoment { Kind = FoodMomentKind.KitchenOpened, OccurredOn = opened.OccurredOn, OccurredAt = opened.OccurredAt, Title = opened.DisplayName },
                sourceId,
                cancellationToken),
            _ => false,
        };

        if (changed)
        {
            await messages.CommitAsync(cancellationToken, new HistoryRecorded());
        }
    }

    /// <summary>
    /// Makes the history match whether the meal is cooked now: one moment while it is (or while its plan is gone, since
    /// clearing a plan keeps its cooking), none once it was taken back. Leftovers never get one. <c>cooked</c> is the
    /// cook to record when the meal is cooked, or null when "cooked" was taken back.
    /// </summary>
    private async Task<bool> RecordCookingAsync(Guid planId, Guid mealId, MealCooked? cooked, Guid sourceId, CancellationToken cancellationToken)
    {
        var meal = (await plans.FindAsync(planId, cancellationToken))?.Meals.FirstOrDefault(meal => meal.Id == mealId);
        var isCooked = meal is null ? cooked is not null : meal.Status == MealStatus.Cooked;
        if (cooked is null && isCooked)
        {
            return false; // cooked again since: the newer cook's own event records it
        }

        await history.RemoveForMealAsync(mealId, cancellationToken);
        if (cooked is null || !isCooked || cooked.IsLeftover)
        {
            return true;
        }

        return await AddMomentAsync(
            new FoodMoment
            {
                Kind = FoodMomentKind.Cooked,
                OccurredOn = cooked.OccurredOn,
                OccurredAt = cooked.OccurredAt,
                RecipeId = cooked.RecipeId,
                MealId = cooked.MealId,
                Slot = cooked.Slot,
                Title = cooked.Title,
                FavouredBy = [.. cooked.FavouredBy],
            },
            sourceId,
            cancellationToken);
    }

    /// <summary>A moment for each recipe still in the library, named as it is now.</summary>
    private async Task<bool> RecordRecipesAsync(
        FoodMomentKind kind, IReadOnlyList<Guid> recipeIds, DateOnly on, DateTimeOffset at, Guid sourceId, CancellationToken cancellationToken)
    {
        var any = false;
        foreach (var id in recipeIds)
        {
            var recipe = await recipes.FindAsync(id, cancellationToken);
            if (recipe is not null)
            {
                any |= await AddMomentAsync(
                    new FoodMoment { Kind = kind, OccurredOn = on, OccurredAt = at, RecipeId = recipe.Id, Title = recipe.Name }, sourceId, cancellationToken);
            }
        }

        return any;
    }

    private async Task<bool> AddMomentAsync(FoodMoment moment, Guid sourceId, CancellationToken cancellationToken)
    {
        moment.SourceId = sourceId;
        await history.AddAsync(moment, cancellationToken);
        return true;
    }

    public async Task<AchievementsResponse> GetAchievementsAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await journalValidation.UserAsync(userId, cancellationToken);
        var unseen = (await unlocks.ListAsync(cancellationToken))
            .Where(unlock => !unlock.Quiet && (user.AchievementsSeenAt is null || unlock.EarnedAt > user.AchievementsSeenAt))
            .Select(unlock => unlock.ToResponse())
            .ToList();
        return await ScoreAsync(cancellationToken) with { Unseen = unseen };
    }

    public async Task MarkAchievementsSeenAsync(Guid userId, AchievementsSeenRequest request, CancellationToken cancellationToken)
    {
        var user = await journalValidation.UserAsync(userId, cancellationToken);
        var shown = (await unlocks.ListAsync(cancellationToken)).FirstOrDefault(unlock => unlock.Id == request.UpTo);
        if (shown is null || shown.EarnedAt <= user.AchievementsSeenAt)
        {
            return;
        }

        user.AchievementsSeenAt = shown.EarnedAt;
        await accounts.SaveUserAsync(user, cancellationToken);
        await messages.CommitAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AchievementUnlockResponse>> CheckAchievementsAsync(Guid? causedBy, CancellationToken cancellationToken)
    {
        var kept = await unlocks.ListAsync(cancellationToken);
        // Earned while achievements are off, a tier is kept but never announced, not even once they are back on.
        var quiet = kept.Count == 0 || !(await featureSettings.GetFeaturesAsync(cancellationToken)).Achievements;
        var fresh = achievements.Unlocks(await ScoreAsync(cancellationToken), kept, clock.GetUtcNow(), causedBy, quiet);
        if (fresh.Count == 0)
        {
            return [];
        }

        foreach (var unlock in fresh)
        {
            await unlocks.AddAsync(unlock, cancellationToken);
        }

        var announced = fresh.Where(unlock => !unlock.Quiet).Select(unlock => unlock.ToResponse()).ToList();
        if (announced.Count > 0)
        {
            await messages.PublishAsync(new AchievementsUnlocked(announced));
        }

        await messages.CommitAsync(cancellationToken);
        return announced;
    }

    private async Task<AchievementsResponse> ScoreAsync(CancellationToken cancellationToken) =>
        achievements.Score(
            await history.ListAsync(cancellationToken),
            await recipes.CountActiveAsync(cancellationToken),
            await favourites.CountAsync(cancellationToken),
            await reviews.CountAsync(cancellationToken),
            await plans.TallyAsync(cancellationToken));

    public async Task<RecipeReviewsResponse> ListReviewsAsync(Guid id, CancellationToken cancellationToken) =>
        await ReviewsAsync((await ActiveAsync(id, cancellationToken)).Id, cancellationToken);

    public async Task<RecipeReviewsResponse> AddReviewAsync(
        Guid id, Guid userId, RecipeReviewRequest request, CancellationToken cancellationToken)
    {
        var (stars, notes) = journalValidation.Review(request);
        var recipe = await ActiveAsync(id, cancellationToken);
        var user = await journalValidation.UserAsync(userId, cancellationToken);
        var review = new RecipeReview
        {
            RecipeId = recipe.Id,
            UserId = user.Id,
            ReviewerName = user.DisplayName,
            Stars = stars,
            Notes = notes,
            ReviewedOn = clock.Today(),
            CreatedAt = clock.GetUtcNow(),
        };
        await reviews.AddAsync(review, cancellationToken);
        await messages.CommitAsync(cancellationToken, new RecipeReviewed(recipe.Id, user.Id, review.Id));
        return await ReviewsAsync(recipe.Id, cancellationToken);
    }

    public async Task<RecipeReviewsResponse> UpdateReviewAsync(
        Guid id, Guid reviewId, Guid userId, RecipeReviewRequest request, CancellationToken cancellationToken)
    {
        var (stars, notes) = journalValidation.Review(request);
        var recipe = await ActiveAsync(id, cancellationToken);
        var review = journalValidation.ReviewOf(await reviews.FindAsync(reviewId, cancellationToken), recipe);
        journalValidation.MayChange(review, userId);

        review.Stars = stars;
        review.Notes = notes;
        review.UpdatedAt = clock.GetUtcNow();
        await reviews.UpdateAsync(review, cancellationToken);
        await messages.CommitAsync(cancellationToken, new RecipeReviewed(recipe.Id, review.UserId, review.Id));
        return await ReviewsAsync(recipe.Id, cancellationToken);
    }

    public async Task<RecipeReviewsResponse> RemoveReviewAsync(
        Guid id, Guid reviewId, Guid userId, bool mayRemoveAnyone, CancellationToken cancellationToken)
    {
        var recipe = await ActiveAsync(id, cancellationToken);
        var review = journalValidation.ReviewOf(await reviews.FindAsync(reviewId, cancellationToken), recipe);
        journalValidation.MayChange(review, userId, mayRemoveAnyone);

        await reviews.RemoveAsync(review.Id, cancellationToken);
        await messages.CommitAsync(cancellationToken, new RecipeReviewRemoved(recipe.Id, review.Id));
        return await ReviewsAsync(recipe.Id, cancellationToken);
    }

    /// <summary>A recipe's reviews, newest first, with their average.</summary>
    private async Task<RecipeReviewsResponse> ReviewsAsync(Guid recipeId, CancellationToken cancellationToken)
    {
        var all = await reviews.ListForRecipeAsync(recipeId, cancellationToken);
        RecipeRating? rating = null;
        if (all.Count > 0)
        {
            rating = new ReviewTally(all.Count, all.Sum(review => review.Stars)).ToRating();
        }

        return new RecipeReviewsResponse(rating, all.Select(review => review.ToResponse()).ToList());
    }

    /// <summary>A recipe as a list row, with who has it as a favourite and how it is rated.</summary>
    private async Task<RecipeSummaryResponse> SummaryAsync(Recipe recipe, CancellationToken cancellationToken) =>
        recipe.ToSummary(
            (await favourites.FavouredByAsync([recipe], cancellationToken))(recipe), (await reviews.RatedAsync([recipe], cancellationToken))(recipe));

    /// <summary>A recipe that can be planned.</summary>
    /// <exception cref="NotFoundException">There is no such recipe, or it has been archived.</exception>
    private async Task<Recipe> ActiveAsync(Guid id, CancellationToken cancellationToken) =>
        recipeValidation.Active(await recipeValidation.RecipeAsync(id, cancellationToken));
}
