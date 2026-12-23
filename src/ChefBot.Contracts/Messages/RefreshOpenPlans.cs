using Wolverine.Attributes;

namespace ChefBot.Contracts.Messages;

/// <summary>
/// Command, at startup: rebuild the leftovers and shopping lists of every plan whose week hasn't ended, so a change to
/// how lists are made, or to the ingredient catalog, reaches plans saved before it.
/// </summary>
[MessageIdentity("chefbot.refresh-open-plans.v1")]
public sealed record RefreshOpenPlans;
