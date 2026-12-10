using ChefBot.Contracts;
using ChefBot.Contracts.Messages;
using ChefBot.Contracts.Services;
using Wolverine.Attributes;

namespace ChefBot.Api.Messaging;

/// <summary>
/// Announces next week as due (<see cref="ScheduledWeekDue"/>) when the weekly schedule's time has come, and schedules
/// the next check. Safe to repeat: a check that isn't the one saved as due does nothing, and a week is announced once.
/// </summary>
[StickyHandler(MessageQueues.Plans)]
public static class CheckWeeklyScheduleHandler
{
    public static Task Handle(CheckWeeklySchedule command, IPlanSettingsManager settings, CancellationToken cancellationToken) =>
        settings.CheckWeeklyScheduleAsync(command, cancellationToken);
}
