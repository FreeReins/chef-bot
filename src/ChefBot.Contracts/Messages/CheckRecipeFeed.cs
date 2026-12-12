using Wolverine.Attributes;

namespace ChefBot.Contracts.Messages;

/// <summary>
/// Command: read a recipe feed, stage the new recipes it links to, and schedule its next check a day later. Only the
/// check saved as due is acted on, so a Check now or a restart that schedules a new one leaves the old one to do
/// nothing.
/// </summary>
/// <param name="FeedId">The feed.</param>
/// <param name="DueAt">When it was scheduled for; null to check now whatever is scheduled.</param>
[MessageIdentity("chefbot.check-recipe-feed.v1")]
public sealed record CheckRecipeFeed(Guid FeedId, DateTimeOffset? DueAt = null);
