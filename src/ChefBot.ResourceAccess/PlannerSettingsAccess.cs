using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;
using ChefBot.ResourceAccess.Persistence;

namespace ChefBot.ResourceAccess;

/// <inheritdoc cref="IPlannerSettingsAccess"/>
internal sealed class PlannerSettingsAccess(ChefBotDbContext db) : IPlannerSettingsAccess
{
    public async Task<PlannerSettings> GetPlannerAsync(CancellationToken cancellationToken) =>
        await db.FindSettingsRowAsync<PlannerSettingsEntity>(cancellationToken) is { } row
            ? new PlannerSettings
            {
                People = row.People,
                ScheduleEnabled = row.ScheduleEnabled,
                ScheduleDay = row.ScheduleDay,
                ScheduleTime = row.ScheduleTime,
                MaxLeftoverDays = row.MaxLeftoverDays,
                IsSaved = true,
            }
            : new PlannerSettings();

    public Task SavePlannerAsync(PlannerSettings settings, CancellationToken cancellationToken) =>
        db.SaveSettingsRowAsync(new PlannerSettingsEntity
        {
            People = settings.People,
            ScheduleEnabled = settings.ScheduleEnabled,
            ScheduleDay = settings.ScheduleDay,
            ScheduleTime = settings.ScheduleTime,
            MaxLeftoverDays = settings.MaxLeftoverDays,
        }, cancellationToken);

    public async Task<ScheduleState> GetScheduleAsync(CancellationToken cancellationToken) =>
        await db.FindSettingsRowAsync<ScheduleStateEntity>(cancellationToken) is { } row
            ? row.ToContract()
            : new ScheduleState();

    public Task SaveScheduleAsync(ScheduleState state, CancellationToken cancellationToken) =>
        db.SaveSettingsRowAsync(state.ToEntity(), cancellationToken);

    public async Task<CalendarFeed> GetCalendarFeedAsync(CancellationToken cancellationToken) =>
        await db.FindSettingsRowAsync<CalendarFeedEntity>(cancellationToken) is { } row
            ? row.ToContract()
            : new CalendarFeed();

    public Task SaveCalendarFeedAsync(CalendarFeed feed, CancellationToken cancellationToken) =>
        db.SaveSettingsRowAsync(feed.ToEntity(), cancellationToken);

    public async Task<CalendarSettings> GetCalendarTimesAsync(CancellationToken cancellationToken) =>
        await db.FindSettingsRowAsync<CalendarSettingsEntity>(cancellationToken) is { } row
            ? new CalendarSettings
            {
                BreakfastTime = row.BreakfastTime,
                LunchTime = row.LunchTime,
                DinnerTime = row.DinnerTime,
                MealMinutes = row.MealMinutes,
                SlowCookerHours = row.SlowCookerHours,
                IsSaved = true,
            }
            : new CalendarSettings();

    public Task SaveCalendarTimesAsync(CalendarSettings settings, CancellationToken cancellationToken) =>
        db.SaveSettingsRowAsync(new CalendarSettingsEntity
        {
            BreakfastTime = settings.BreakfastTime,
            LunchTime = settings.LunchTime,
            DinnerTime = settings.DinnerTime,
            MealMinutes = settings.MealMinutes,
            SlowCookerHours = settings.SlowCookerHours,
        }, cancellationToken);
}
