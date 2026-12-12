using ChefBot.Contracts;
using ChefBot.Contracts.Messages;
using ChefBot.Contracts.Services;
using Wolverine.Attributes;

namespace ChefBot.Api.Messaging;

/// <summary>
/// The first step of delivering one of the day's reminders: Planning works out what the plan still needs and
/// publishes it, and <see cref="PlanNeedsWorkedOutHandler"/> words and delivers the reminder. It changes nothing, so
/// a second run only publishes the same needs again. It stays on the <c>notifications</c> queue, where reminders
/// queued before an upgrade are waiting.
/// </summary>
[StickyHandler(MessageQueues.Notifications)]
public static class SendReminderHandler
{
    public static Task Handle(SendReminder command, IPlanViewManager plans, CancellationToken cancellationToken) =>
        plans.PublishNeedsForReminderAsync(command, cancellationToken);
}
