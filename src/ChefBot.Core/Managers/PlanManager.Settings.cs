using ChefBot.Contracts.Messages;
using ChefBot.Core.Planning.Engines;
using ChefBot.Core.Planning.Mapping;
using ChefBot.Utilities;

namespace ChefBot.Core.Managers;

/// <content>The planning settings (people, the weekly schedule and leftovers) and the calendar feed's meal times.</content>
internal sealed partial class PlanManager
{
    public async Task<PlannerSettingsResponse> GetPlannerSettingsAsync(CancellationToken cancellationToken)
    {
        var current = await plannerSettings.GetPlannerAsync(cancellationToken);
        return current.ToResponse(WeeklySchedule.NextScheduledStaging(current, clock.GetLocalNow()));
    }

    public async Task<PlannerSettingsResponse> SavePlannerSettingsAsync(PlannerSettingsRequest request, CancellationToken cancellationToken)
    {
        var fresh = PlanValidationEngine.Planning(request);
        using var _ = await writeLock.AcquireAsync(cancellationToken);
        var before = await plannerSettings.GetPlannerAsync(cancellationToken);
        await plannerSettings.SavePlannerAsync(fresh, cancellationToken);

        // Weeks still being reviewed follow the new count and leftovers; confirmed weeks are being shopped for as they are.
        if (fresh.People != before.People || fresh.MaxLeftoverDays != before.MaxLeftoverDays)
        {
            var stock = await SnapshotAsync(cancellationToken);
            var stores = await shoppingSettings.ListStoresAsync(cancellationToken);
            foreach (var plan in await plans.ListOpenAsync(clock.Today(), cancellationToken))
            {
                if (plan.Status == PlanStatus.Staged)
                {
                    MealPlacement.Resize(plan, fresh.People);
                    await ReconcileAsync(plan, stock, cancellationToken, stores);
                }
            }
        }

        await ScheduleWeeklyCheckAsync(cancellationToken);
        await messages.CommitAsync(cancellationToken);
        fresh.IsSaved = true;
        return fresh.ToResponse(WeeklySchedule.NextScheduledStaging(fresh, clock.GetLocalNow()));
    }

    public async Task<CalendarTimesResponse> GetCalendarTimesAsync(CancellationToken cancellationToken) =>
        (await plannerSettings.GetCalendarTimesAsync(cancellationToken)).ToResponse();

    public async Task<CalendarTimesResponse> SaveCalendarTimesAsync(CalendarTimesRequest request, CancellationToken cancellationToken)
    {
        var times = PlanValidationEngine.CalendarTimes(request);
        await plannerSettings.SaveCalendarTimesAsync(times, cancellationToken);
        await messages.CommitAsync(cancellationToken);
        times.IsSaved = true;
        return times.ToResponse();
    }
}
