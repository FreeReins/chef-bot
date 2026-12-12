using ChefBot.Contracts;
using ChefBot.Contracts.Messages;
using ChefBot.Contracts.Services;
using Wolverine.Attributes;

namespace ChefBot.Api.Messaging;

/// <summary>At startup, checks the recipe feeds that are due and schedules the others' daily checks again.</summary>
[StickyHandler(MessageQueues.Feeds)]
public static class CheckRecipeFeedsHandler
{
    public static Task Handle(CheckRecipeFeeds command, IRecipeFeedManager feeds, CancellationToken cancellationToken) =>
        feeds.CheckDueFeedsAsync(cancellationToken);
}
