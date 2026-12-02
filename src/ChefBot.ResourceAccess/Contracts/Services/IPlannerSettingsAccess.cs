using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.ResourceAccess.Contracts.Services;

/// <summary>The planner's settings and state: who plans are for, the weekly schedule, and the calendar feed. Defaults are returned when none are saved yet.</summary>
public interface IPlannerSettingsAccess
{
    /// <summary>The people plans are for, the weekly schedule and how long leftovers keep, or the defaults when never saved.</summary>
    Task<PlannerSettings> GetPlannerAsync(CancellationToken cancellationToken);

    Task SavePlannerAsync(PlannerSettings settings, CancellationToken cancellationToken);

    Task<ScheduleState> GetScheduleAsync(CancellationToken cancellationToken);

    Task SaveScheduleAsync(ScheduleState state, CancellationToken cancellationToken);

    /// <summary>The calendar feed; one with an empty token when it has never been turned on.</summary>
    Task<CalendarFeed> GetCalendarFeedAsync(CancellationToken cancellationToken);

    Task SaveCalendarFeedAsync(CalendarFeed feed, CancellationToken cancellationToken);

    /// <summary>When meals appear in the calendar feed, or the defaults when never saved.</summary>
    Task<CalendarSettings> GetCalendarTimesAsync(CancellationToken cancellationToken);

    Task SaveCalendarTimesAsync(CalendarSettings settings, CancellationToken cancellationToken);
}
