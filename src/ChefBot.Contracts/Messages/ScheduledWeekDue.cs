using Wolverine.Attributes;

namespace ChefBot.Contracts.Messages;

/// <summary>
/// Event: the weekly schedule's time has come for this week, so its plan should be staged unless it already has one.
/// Published once per week, when <see cref="CheckWeeklySchedule"/> finds the schedule due.
/// </summary>
/// <param name="WeekStart">The first day of the week to stage.</param>
[MessageIdentity("chefbot.scheduled-week-due.v1")]
public sealed record ScheduledWeekDue(DateOnly WeekStart);
