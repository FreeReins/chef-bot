using ChefBot.Contracts;
using ChefBot.Contracts.Messages;
using ChefBot.Contracts.Services;
using Wolverine.Attributes;

namespace ChefBot.Api.Messaging;

/// <summary>
/// Stages the week the weekly schedule is due for. Safe to repeat: a week that already has a plan is left as it is.
/// </summary>
[StickyHandler(MessageQueues.Plans)]
public static class ScheduledWeekDueHandler
{
    public static async Task Handle(ScheduledWeekDue message, IPlanManager plans, ILogger<ScheduledWeekDue> logger, CancellationToken cancellationToken)
    {
        try
        {
            await plans.StageScheduledWeekAsync(message.WeekStart, cancellationToken);
        }
        catch (ChefBotException exception)
        {
            // For example an empty recipe library. Next week gets another try.
            logger.LogWarning("The weekly plan couldn't be staged: {Reason}", exception.Message);
        }
    }
}
