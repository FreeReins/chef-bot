using ChefBot.Contracts;
using ChefBot.Contracts.Messages;
using ChefBot.Contracts.Services;
using Wolverine.Attributes;

namespace ChefBot.Api.Messaging;

/// <summary>
/// Brings the open plans in line with changed planning settings: staged weeks take the new number of people, and
/// leftovers and shopping lists follow how long leftovers keep and when food counts as expiring.
/// </summary>
[StickyHandler(MessageQueues.Plans)]
public static class PlanningSettingsChangedHandler
{
    public static Task Handle(PlanningSettingsChanged message, IPlanManager plans, CancellationToken cancellationToken) =>
        plans.RefreshOpenPlansAsync(cancellationToken);
}
