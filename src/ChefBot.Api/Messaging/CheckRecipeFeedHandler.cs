using ChefBot.Contracts;
using ChefBot.Contracts.Messages;
using ChefBot.Contracts.Services;
using Wolverine.Attributes;

namespace ChefBot.Api.Messaging;

/// <summary>Reads a recipe feed and stages the new recipes it links to, then schedules its next check.</summary>
[StickyHandler(MessageQueues.Feeds)]
public static class CheckRecipeFeedHandler
{
    public static async Task Handle(
        CheckRecipeFeed command, IRecipeFeedManager feeds, ILogger<CheckRecipeFeed> logger, CancellationToken cancellationToken)
    {
        var outcome = await feeds.CheckFeedAsync(command, cancellationToken);
        if (outcome is not null)
        {
            // The outcome is also kept on the feed, where an admin sees it in Settings.
            logger.LogInformation("Recipe feed {FeedId} checked: {Outcome}", command.FeedId, outcome);
        }
    }
}
