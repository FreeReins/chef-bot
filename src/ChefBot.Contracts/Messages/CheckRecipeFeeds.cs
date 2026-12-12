using Wolverine.Attributes;

namespace ChefBot.Contracts.Messages;

/// <summary>
/// Command, sent at startup: check every recipe feed whose daily check is due or was missed while ChefBot was off, and
/// schedule the others' again, since a restore brings back feeds without their scheduled checks.
/// </summary>
[MessageIdentity("chefbot.check-recipe-feeds.v1")]
public sealed record CheckRecipeFeeds;
