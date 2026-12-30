using ChefBot.Contracts;
using ChefBot.Contracts.Messages;
using ChefBot.Contracts.Services;
using ChefBot.Recipes.Engines;
using ChefBot.Recipes.Engines.Contracts;
using ChefBot.Recipes.Engines.Transformation;
using ChefBot.Recipes.Extensions;
using ChefBot.Recipes.Mapping;
using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;
using ChefBot.Utilities;

namespace ChefBot.Recipes.Managers;

/// <inheritdoc cref="IRecipeFeedManager"/>
internal sealed class RecipeFeedManager(
    IRecipeFeedAccess feeds,
    IRecipeAccess recipes,
    IWebPageAccess web,
    ICookbookAccess cookbooks,
    IAdvancedSettingsAccess advancedSettings,
    IFeatureSettingsAccess featureSettings,
    IMessageAccess messages,
    TransformationEngine transformation,
    RecipeFeedEngine feedRules,
    RecipeValidationEngine recipeValidation,
    RecipeHealthEngine recipeHealth,
    TimeProvider clock) : IRecipeFeedManager
{
    public async Task<IReadOnlyList<RecipeFeedResponse>> ListFeedsAsync(CancellationToken cancellationToken)
    {
        var waiting = await feeds.ListWaitingAsync(cancellationToken);
        return (await feeds.ListFeedsAsync(cancellationToken))
            .Select(feed => feed.ToResponse(waiting.Count(staged => staged.FeedId == feed.Id)))
            .ToList();
    }

    public async Task<RecipeFeedResponse> AddFeedAsync(RecipeFeedRequest request, CancellationToken cancellationToken)
    {
        (await featureSettings.GetFeaturesAsync(cancellationToken)).RequireRecipeFeeds();
        var url = recipeValidation.FeedAddress(request.Url);
        recipeValidation.FeedNotAdded(url, await feeds.ListFeedsAsync(cancellationToken));

        // Read once now, so a wrong address is refused here rather than failing quietly every day.
        var contents = feedRules.Read(feedRules.Reader(url), url, await web.FetchFeedAsync(url, cancellationToken));
        var feed = new RecipeFeed
        {
            Url = url.AbsoluteUri,
            Title = contents.Title,
            AddedAt = clock.GetUtcNow(),
            LastResult = "Looking for recipes for the first time.",
        };
        await feeds.SaveFeedAsync(feed, cancellationToken);
        await messages.PublishAsync(new CheckRecipeFeed(feed.Id));
        await messages.CommitAsync(cancellationToken, new RecipeFeedsChanged());
        return feed.ToResponse(waiting: 0);
    }

    public async Task RemoveFeedAsync(Guid id, CancellationToken cancellationToken)
    {
        var feed = (await feeds.FindFeedAsync(id, cancellationToken)).OrNotFound("That feed is already gone.");
        await feeds.RemoveFeedAsync(feed.Id, cancellationToken);
        await messages.CommitAsync(cancellationToken, new RecipeFeedsChanged());
    }

    public async Task CheckFeedsNowAsync(CancellationToken cancellationToken)
    {
        (await featureSettings.GetFeaturesAsync(cancellationToken)).RequireRecipeFeeds();
        foreach (var feed in await feeds.ListFeedsAsync(cancellationToken))
        {
            await messages.PublishAsync(new CheckRecipeFeed(feed.Id));
        }

        await messages.CommitAsync(cancellationToken);
    }

    public async Task CheckDueFeedsAsync(CancellationToken cancellationToken)
    {
        if (!(await featureSettings.GetFeaturesAsync(cancellationToken)).RecipeFeeds)
        {
            return; // turning the feeds on asks for this again
        }

        var now = clock.GetUtcNow();
        foreach (var feed in await feeds.ListFeedsAsync(cancellationToken))
        {
            // A check already scheduled for the same time may still be waiting too; whichever runs first moves the
            // due time on, and the other then does nothing.
            if (feed.DueAt is { } due && due > now)
            {
                await messages.ScheduleAsync(new CheckRecipeFeed(feed.Id, due), due);
            }
            else
            {
                await messages.PublishAsync(new CheckRecipeFeed(feed.Id, feed.DueAt));
            }
        }

        await messages.CommitAsync(cancellationToken);
    }

    public async Task<string?> CheckFeedAsync(CheckRecipeFeed command, CancellationToken cancellationToken)
    {
        if (!(await featureSettings.GetFeaturesAsync(cancellationToken)).RecipeFeeds)
        {
            return null; // the feed keeps its due time, so it is checked once the feeds are back on
        }

        var feed = await feeds.FindFeedAsync(command.FeedId, cancellationToken);
        if (feed is null || (command.DueAt is not null && command.DueAt != feed.DueAt))
        {
            return null; // removed since, or a newer check was scheduled
        }

        try
        {
            feed.LastResult = await StageNewRecipesAsync(feed, cancellationToken);
        }
        catch (Exception exception) when (exception is RecipeSourceException or RuleViolationException)
        {
            feed.LastResult = feedRules.Failed(exception.Message);
        }

        var now = clock.GetUtcNow();
        feed.CheckedAt = now;
        feed.DueAt = (now + feedRules.CheckEvery).ToWholeSecond(); // the database keeps microseconds, the message all of it
        await feeds.SaveFeedAsync(feed, cancellationToken);
        await messages.ScheduleAsync(new CheckRecipeFeed(feed.Id, feed.DueAt), feed.DueAt.Value);
        await messages.CommitAsync(cancellationToken, new RecipeFeedsChanged());
        return feed.LastResult;
    }

    public async Task<IReadOnlyList<StagedRecipeResponse>> ListStagedAsync(CancellationToken cancellationToken)
    {
        var all = await feeds.ListFeedsAsync(cancellationToken);
        var waiting = new List<StagedRecipeResponse>();
        foreach (var staged in await feeds.ListWaitingAsync(cancellationToken))
        {
            if (staged.Recipe is { } recipe)
            {
                waiting.Add(staged.ToResponse(recipe, all.FirstOrDefault(feed => feed.Id == staged.FeedId)));
            }
        }

        return waiting;
    }

    public async Task<RecipeResponse> AddStagedAsync(Guid id, CancellationToken cancellationToken)
    {
        var (staged, text) = recipeValidation.Waiting(await feeds.FindStagedAsync(id, cancellationToken));
        var library = await recipes.ListAllPlainAsync(cancellationToken);
        recipeValidation.PageNotInLibrary(staged.PageUrl, library);
        recipeValidation.NameNotInLibrary(text, library);
        recipeValidation.Recipe(text);

        var recipe = new Recipe();
        transformation.ApplyText(text, recipe, clock.GetUtcNow());
        staged.Status = StagedRecipeStatus.Added;
        await recipes.SaveAsync(recipe, cancellationToken);
        await feeds.SaveStagedAsync(staged, cancellationToken);
        if (recipe.PendingImages().Count > 0)
        {
            var alternates = transformation.PhotoAlternates(text, recipe);
            await messages.PublishAsync(new FetchRecipeImages(recipe.Id, alternates.Count > 0 ? alternates : null));
        }

        await messages.CommitAsync(
            cancellationToken, new RecipesAdded([recipe.Id], clock.Today(), clock.GetUtcNow()), new RecipeFeedsChanged());
        return recipe.ToResponse([], null, recipeHealth.Issues(recipe), cookbookNames: await cookbooks.CookbookNamesAsync(cancellationToken));
    }

    public async Task DismissStagedAsync(Guid id, CancellationToken cancellationToken)
    {
        var (staged, _) = recipeValidation.Waiting(await feeds.FindStagedAsync(id, cancellationToken));
        staged.Status = StagedRecipeStatus.Dismissed;
        await feeds.SaveStagedAsync(staged, cancellationToken);
        await messages.CommitAsync(cancellationToken, new RecipeFeedsChanged());
    }

    /// <summary>
    /// Reads the feed, then each new page it links to, staging the recipes found and noting the pages that had none,
    /// and forgets what the feed no longer lists. A page that can't be downloaded is left to the next check.
    /// </summary>
    /// <returns>What the check found.</returns>
    /// <exception cref="RecipeSourceException">The feed couldn't be downloaded.</exception>
    /// <exception cref="RuleViolationException">The download isn't a feed.</exception>
    private async Task<string> StageNewRecipesAsync(RecipeFeed feed, CancellationToken cancellationToken)
    {
        var url = new Uri(feed.Url);
        var contents = feedRules.Read(feedRules.Reader(url), url, await web.FetchFeedAsync(url, cancellationToken));
        feed.Title = contents.Title ?? feed.Title;

        var known = await feeds.ListStagedAsync(cancellationToken);
        var library = await recipes.ListAllPlainAsync(cancellationToken);
        var words = (await advancedSettings.GetAdvancedAsync(cancellationToken)).Words;
        var (pages, later) = feedRules.PagesToRead(contents, known, library);
        var tally = new FeedCheckTally(Later: later);
        foreach (var page in pages)
        {
            var staged = new StagedRecipe { FeedId = feed.Id, PageUrl = transformation.SourceAddress(page), FoundAt = clock.GetUtcNow() };
            try
            {
                var reader = transformation.PageReader(page);
                var text = transformation.ReadPage(reader, page, await web.FetchAsync(reader.PageToFetch(page), cancellationToken), words);
                recipeValidation.Recipe(text);
                staged.Recipe = text;
                staged.Status = feedRules.StatusFor(text, library);
                if (staged.Status == StagedRecipeStatus.Waiting)
                {
                    tally = tally with { Found = tally.Found + 1 };
                }
                else if (staged.Status == StagedRecipeStatus.Skipped)
                {
                    tally = tally with { InLibrary = tally.InLibrary + 1 }; // the library has a recipe of the same name
                }
            }
            catch (RuleViolationException)
            {
                staged.Status = StagedRecipeStatus.Skipped; // an article, a round-up or a page with no recipe on it
                tally = tally with { NotRecipes = tally.NotRecipes + 1 };
            }
            catch (RecipeSourceException)
            {
                tally = tally with { Failed = tally.Failed + 1 };
                continue;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // A page a reader trips over is passed over, so one odd page can't stop the feed being checked, but
                // the outcome names it so the fault can be found.
                staged.Status = StagedRecipeStatus.Skipped;
                tally = tally with
                {
                    Unreadable = tally.Unreadable + 1,
                    FirstProblem = tally.FirstProblem ?? feedRules.ReaderProblem(page, exception),
                };
            }

            if (staged.Status != StagedRecipeStatus.Waiting)
            {
                staged.Recipe = null;
            }

            await feeds.SaveStagedAsync(staged, cancellationToken);
        }

        await feeds.RemoveStagedAsync(feedRules.Forgotten(feed.Id, contents, known), cancellationToken);
        return feedRules.Outcome(tally);
    }
}
