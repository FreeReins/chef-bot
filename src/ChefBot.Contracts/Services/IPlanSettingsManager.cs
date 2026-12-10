using ChefBot.Contracts.Messages;

namespace ChefBot.Contracts.Services;

/// <summary>
/// The settings plans are made with: how many people they are for, how long leftovers keep and the weekly schedule,
/// the plan styles weeks are planned in, and the meal plan's calendar feed and when meals appear in it. It never
/// changes a plan itself: when plans should follow a change, it publishes an event that <see cref="IPlanManager"/> handles.
/// </summary>
public interface IPlanSettingsManager
{
    /// <summary>The meal plan's calendar feed, with its address under <paramref name="site"/>, ChefBot's own address.</summary>
    Task<CalendarFeedResponse> GetCalendarFeedAsync(Uri site, CancellationToken cancellationToken);

    /// <summary>Turns the calendar feed on with a new address. An address made before stops working.</summary>
    Task<CalendarFeedResponse> StartCalendarFeedAsync(Uri site, CancellationToken cancellationToken);

    /// <summary>Turns the calendar feed off. Its address stops working.</summary>
    Task<CalendarFeedResponse> StopCalendarFeedAsync(CancellationToken cancellationToken);

    /// <summary>
    /// The calendar feed's text (iCalendar): the meals of the confirmed plans from last week on, linking to their
    /// recipes under <paramref name="site"/>.
    /// </summary>
    /// <exception cref="NotFoundException">The feed is off, or <paramref name="token"/> isn't its secret.</exception>
    Task<string> GetCalendarAsync(string token, Uri site, CancellationToken cancellationToken);

    /// <summary>When meals appear in the calendar feed.</summary>
    Task<CalendarTimesResponse> GetCalendarTimesAsync(CancellationToken cancellationToken);

    /// <summary>Saves when meals appear in the calendar feed. Subscribed calendars pick it up when they next refresh.</summary>
    Task<CalendarTimesResponse> SaveCalendarTimesAsync(CalendarTimesRequest request, CancellationToken cancellationToken);

    /// <summary>The household's plan styles, the starter styles that can be added, and the tags and ingredients rules can use.</summary>
    Task<PlanStylesResponse> GetStylesAsync(CancellationToken cancellationToken);

    /// <summary>Replaces the household's plan styles. Plans already made keep the style they were made with.</summary>
    Task<PlanStylesResponse> SaveStylesAsync(SavePlanStylesRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Takes a removed cookbook out of the plan styles' cookbook rules, dropping any rule left without a cookbook.
    /// Run after <see cref="CookbookRemoved"/>; running it again changes nothing.
    /// </summary>
    /// <returns>How many rules were dropped.</returns>
    Task<int> ForgetCookbookAsync(Guid cookbookId, CancellationToken cancellationToken);

    /// <summary>
    /// Publishes <see cref="ScheduledWeekDue"/> when the weekly schedule's time has come, once per week, so next week's
    /// plan is staged unless it already has one, then schedules the next check for when the schedule next fires. A check that isn't the one saved
    /// as due does nothing, so only one is ever waiting.
    /// </summary>
    Task CheckWeeklyScheduleAsync(CheckWeeklySchedule command, CancellationToken cancellationToken);

    /// <summary>When the weekly schedule next stages a plan, or null when it is switched off.</summary>
    Task<DateTimeOffset?> NextScheduledStagingAsync(CancellationToken cancellationToken);

    /// <summary>How many people plans are for, when next week is planned by itself, and how long leftovers keep.</summary>
    Task<PlannerSettingsResponse> GetPlannerSettingsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Saves how many people plans are for, the weekly schedule and how long leftovers keep. When the number of people
    /// or how long leftovers keep changed, publishes <see cref="PlanningSettingsChanged"/>: weeks not yet confirmed are
    /// then resized in the background, with their shopping lists; confirmed weeks keep their size.
    /// </summary>
    Task<PlannerSettingsResponse> SavePlannerSettingsAsync(PlannerSettingsRequest request, CancellationToken cancellationToken);
}
