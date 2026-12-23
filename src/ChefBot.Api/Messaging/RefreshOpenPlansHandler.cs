using ChefBot.Contracts;
using ChefBot.Contracts.Messages;
using ChefBot.Contracts.Services;
using Wolverine.Attributes;

namespace ChefBot.Api.Messaging;

/// <summary>
/// Rebuilds the open plans' leftovers and shopping lists with the current rules and catalog. Safe to run twice: items
/// still to buy keep their ids, so a page open across a restart can still tick them off.
/// </summary>
[StickyHandler(MessageQueues.Plans)]
public static class RefreshOpenPlansHandler
{
    public static Task Handle(RefreshOpenPlans message, IPlanManager plans, CancellationToken cancellationToken) =>
        plans.RefreshOpenPlansAsync(cancellationToken);
}
