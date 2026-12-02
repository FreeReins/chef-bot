using ChefBot.Contracts;
using ChefBot.Contracts.Messages;
using ChefBot.Contracts.Services;
using Wolverine.Attributes;

namespace ChefBot.Api.Messaging;

/// <summary>Brings the open plans' shopping lists in line with changed advanced planning settings, such as when food counts as expiring.</summary>
[StickyHandler(MessageQueues.Plans)]
public static class PlanningSettingsChangedHandler
{
    public static Task Handle(PlanningSettingsChanged message, IPlanManager plans, CancellationToken cancellationToken) =>
        plans.RefreshOpenPlansAsync(cancellationToken);
}
