using ChefBot.Contracts;
using ChefBot.Contracts.Messages;
using ChefBot.Contracts.Services;
using Wolverine;
using Wolverine.Attributes;

namespace ChefBot.Api.Messaging;

/// <summary>Tells everyone in their inbox when the weekly schedule stages a plan. Handling it twice adds nothing.</summary>
[StickyHandler(MessageQueues.Inbox)]
public static class PlanStagedInboxHandler
{
    public static Task Handle(PlanStaged message, Envelope envelope, INotificationManager notifications, CancellationToken cancellationToken) =>
        notifications.AnnouncePlanStagedAsync(message, envelope.Id, cancellationToken);
}
