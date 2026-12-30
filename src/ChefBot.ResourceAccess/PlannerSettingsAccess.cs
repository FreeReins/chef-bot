using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;
using ChefBot.ResourceAccess.Persistence;

namespace ChefBot.ResourceAccess;

/// <inheritdoc cref="IPlannerSettingsAccess"/>
internal sealed class PlannerSettingsAccess(ChefBotDbContext db) : IPlannerSettingsAccess
{
    public async Task<PlannerSettings> GetPlannerAsync(CancellationToken cancellationToken)
    {
        if (await db.FindSettingsRowAsync<PlannerSettingsEntity>(cancellationToken) is not { } row)
        {
            return new PlannerSettings();
        }

        // Rows and backups from when up to 7 days could be saved are read as the most allowed now.
        var settings = row.ToContract();
        settings.MaxLeftoverDays = Math.Min(settings.MaxLeftoverDays, PlannerSettings.LongestLeftoverDays);
        return settings;
    }

    public Task SavePlannerAsync(PlannerSettings settings, CancellationToken cancellationToken) =>
        db.SaveSettingsRowAsync(settings.ToEntity(), cancellationToken);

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
            ? row.ToContract()
            : new CalendarSettings();

    public Task SaveCalendarTimesAsync(CalendarSettings settings, CancellationToken cancellationToken) =>
        db.SaveSettingsRowAsync(settings.ToEntity(), cancellationToken);
}
