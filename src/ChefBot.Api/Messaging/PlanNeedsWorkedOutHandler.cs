using ChefBot.Contracts;
using ChefBot.Contracts.Messages;
using ChefBot.Contracts.Services;
using Wolverine.Attributes;

namespace ChefBot.Api.Messaging;

/// <summary>
/// Delivers one of the day's reminders to the webhook, once Planning has said what the plan still needs. A webhook
/// that is down is tried again later by the message bus, with the needs Planning worked out first: the rest of the
/// reminder is worded afresh, so at worst a retry's "nothing on the plan uses it" advice is a few minutes old. One
/// that answers with a lasting problem, such as a wrong address, is logged.
/// </summary>
[StickyHandler(MessageQueues.Notifications)]
public static class PlanNeedsWorkedOutHandler
{
    public static async Task Handle(PlanNeedsWorkedOut message, INotificationManager notifications, ILogger<PlanNeedsWorkedOut> logger, CancellationToken cancellationToken)
    {
        var run = await notifications.SendReminderAsync(message, cancellationToken);
        if (run.Problems.Count > 0)
        {
            logger.LogWarning("A reminder wasn't delivered: {Problems}", string.Join("; ", run.Problems));
        }
    }
}
