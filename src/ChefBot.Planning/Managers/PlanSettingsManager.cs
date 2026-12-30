using ChefBot.Contracts.Messages;
using ChefBot.Contracts.Services;
using ChefBot.Planning.Engines;
using ChefBot.Planning.Mapping;
using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;
using ChefBot.Utilities;

namespace ChefBot.Planning.Managers;

/// <inheritdoc cref="IPlanSettingsManager"/>
internal sealed class PlanSettingsManager(
    IPlanAccess plans,
    IRecipeAccess recipes,
    ICookbookAccess cookbooks,
    IPlannerSettingsAccess plannerSettings,
    IFeatureSettingsAccess featureSettings,
    IPlanStyleAccess planStyleSettings,
    IKnownPlanStyleAccess knownStyles,
    IMessageAccess messages,
    CalendarEngine calendar,
    ScheduleEngine weeklySchedule,
    PlanValidationEngine planValidation,
    IngredientCatalog catalog,
    PlanWriteLock writeLock,
    TimeProvider clock) : IPlanSettingsManager
{
    public async Task<CalendarFeedResponse> GetCalendarFeedAsync(Uri site, CancellationToken cancellationToken) =>
        Describe(await plannerSettings.GetCalendarFeedAsync(cancellationToken), site);

    public async Task<CalendarFeedResponse> StartCalendarFeedAsync(Uri site, CancellationToken cancellationToken)
    {
        var feed = new CalendarFeed { Token = calendar.NewToken(), CreatedAt = clock.GetUtcNow() };
        await plannerSettings.SaveCalendarFeedAsync(feed, cancellationToken);
        await messages.CommitAsync(cancellationToken);
        return Describe(feed, site);
    }

    public async Task<CalendarFeedResponse> StopCalendarFeedAsync(CancellationToken cancellationToken)
    {
        await plannerSettings.SaveCalendarFeedAsync(new CalendarFeed(), cancellationToken);
        await messages.CommitAsync(cancellationToken);
        return new CalendarFeedResponse(null, null);
    }

    public async Task<string> GetCalendarAsync(string token, Uri site, CancellationToken cancellationToken)
    {
        Rule.Found(
            (await featureSettings.GetFeaturesAsync(cancellationToken)).CalendarFeed
            && calendar.Matches(await plannerSettings.GetCalendarFeedAsync(cancellationToken), token),
            "There is no calendar at that address. Copy the address again from ChefBot's settings.");

        var weeks = await plans.ListOpenAsync(clock.Today().AddDays(-7), cancellationToken);
        var times = await plannerSettings.GetCalendarTimesAsync(cancellationToken);
        return calendar.Write(weeks.Where(plan => plan.Status == PlanStatus.Confirmed), site, clock.GetUtcNow(), times);
    }

    public async Task<CalendarTimesResponse> GetCalendarTimesAsync(CancellationToken cancellationToken) =>
        (await plannerSettings.GetCalendarTimesAsync(cancellationToken)).ToResponse();

    public async Task<CalendarTimesResponse> SaveCalendarTimesAsync(CalendarTimesRequest request, CancellationToken cancellationToken)
    {
        var times = planValidation.CalendarTimes(request);
        await plannerSettings.SaveCalendarTimesAsync(times, cancellationToken);
        await messages.CommitAsync(cancellationToken);
        times.IsSaved = true;
        return times.ToResponse();
    }

    public async Task<PlanStylesResponse> GetStylesAsync(CancellationToken cancellationToken) =>
        await DescribeStylesAsync(await planStyleSettings.ListPlanStylesAsync(cancellationToken), cancellationToken);

    public async Task<PlanStylesResponse> SaveStylesAsync(SavePlanStylesRequest request, CancellationToken cancellationToken)
    {
        var details = planValidation.PlanStyles(request.Styles);
        await planValidation.CookbookRulesAsync(details, cancellationToken);
        using var _ = await writeLock.AcquireAsync(cancellationToken);
        var styles = details.ToStyles(await planStyleSettings.ListPlanStylesAsync(cancellationToken));

        await planStyleSettings.SavePlanStylesAsync(styles, cancellationToken);
        await messages.CommitAsync(cancellationToken);
        return await DescribeStylesAsync(styles, cancellationToken);
    }

    public async Task<int> ForgetCookbookAsync(Guid cookbookId, CancellationToken cancellationToken)
    {
        using var _ = await writeLock.AcquireAsync(cancellationToken);
        var styles = await planStyleSettings.ListPlanStylesAsync(cancellationToken);
        var id = cookbookId.ToString();
        var changed = 0;
        var dropped = 0;
        foreach (var style in styles)
        {
            foreach (var rule in style.Rules.Where(rule => rule.Match == RecipeMatchKind.Cookbook))
            {
                changed += rule.Values.RemoveAll(value => string.Equals(value, id, StringComparison.OrdinalIgnoreCase));
            }

            dropped += style.Rules.RemoveAll(rule => rule.Match == RecipeMatchKind.Cookbook && rule.Values.Count == 0);
        }

        if (changed > 0)
        {
            await planStyleSettings.SavePlanStylesAsync(styles, cancellationToken);
            await messages.CommitAsync(cancellationToken);
        }

        return dropped;
    }

    public async Task<PlannerSettingsResponse> GetPlannerSettingsAsync(CancellationToken cancellationToken)
    {
        var current = await plannerSettings.GetPlannerAsync(cancellationToken);
        return current.ToResponse(weeklySchedule.NextScheduledStaging(current, clock.GetLocalNow()));
    }

    public async Task<PlannerSettingsResponse> SavePlannerSettingsAsync(PlannerSettingsRequest request, CancellationToken cancellationToken)
    {
        var fresh = planValidation.Planning(request);
        using var _ = await writeLock.AcquireAsync(cancellationToken);
        var before = await plannerSettings.GetPlannerAsync(cancellationToken);
        await plannerSettings.SavePlannerAsync(fresh, cancellationToken);

        // Weeks still being reviewed follow the new count and leftovers in the background.
        if (fresh.People != before.People || fresh.MaxLeftoverDays != before.MaxLeftoverDays)
        {
            await messages.PublishAsync(new PlanningSettingsChanged());
        }

        await ScheduleWeeklyCheckAsync(cancellationToken);
        await messages.CommitAsync(cancellationToken);
        fresh.IsSaved = true;
        return fresh.ToResponse(weeklySchedule.NextScheduledStaging(fresh, clock.GetLocalNow()));
    }

    public async Task<DateTimeOffset?> NextScheduledStagingAsync(CancellationToken cancellationToken) =>
        weeklySchedule.NextScheduledStaging(await plannerSettings.GetPlannerAsync(cancellationToken), clock.GetLocalNow());

    /// <remarks>
    /// One scheduled <see cref="CheckWeeklySchedule"/> at a time, due when the schedule next fires. The one saved as due
    /// (<c>ScheduleState.WeeklyDueAt</c>) is the only one acted on, so scheduling afresh, after a settings change or a
    /// restart, leaves any older one to do nothing.
    /// </remarks>
    public async Task CheckWeeklyScheduleAsync(CheckWeeklySchedule command, CancellationToken cancellationToken)
    {
        var state = await plannerSettings.GetScheduleAsync(cancellationToken);
        if (command.DueAt is not null && command.DueAt != state.WeeklyDueAt)
        {
            return;
        }

        var schedule = await plannerSettings.GetPlannerAsync(cancellationToken);
        if (weeklySchedule.ScheduledWeekDue(schedule, clock.GetLocalNow(), state.LastStagedWeek) is DateOnly week)
        {
            // Recorded with the event, so a week that can't be planned (say, no recipes yet) isn't tried again and again.
            state.LastStagedWeek = week;
            await plannerSettings.SaveScheduleAsync(state, cancellationToken);
            await messages.PublishAsync(new ScheduledWeekDue(week));
        }

        await ScheduleWeeklyCheckAsync(cancellationToken);
        await messages.CommitAsync(cancellationToken);
    }

    private static CalendarFeedResponse Describe(CalendarFeed feed, Uri site)
    {
        if (feed.Token.Length == 0)
        {
            return new CalendarFeedResponse(null, null);
        }

        var address = new Uri(site, $"api/calendar/{feed.Token}/meals.ics").AbsoluteUri;
        return new CalendarFeedResponse(address, feed.CreatedAt);
    }

    private async Task<PlanStylesResponse> DescribeStylesAsync(IReadOnlyList<PlanStyle> styles, CancellationToken cancellationToken)
    {
        var tags = (await recipes.ListActiveTagsAsync(cancellationToken))
            .Where(tag => !string.IsNullOrWhiteSpace(tag))
            .Select(tag => tag.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();
        return new PlanStylesResponse(
            styles.Select(style => style.ToResponse()).ToList(),
            knownStyles.All().Select(style => style.ToResponse(saved: false)).ToList(),
            tags,
            catalog.Entries.Where(entry => !entry.PantryStaple).Select(entry => entry.Name).Order(StringComparer.Ordinal).ToList(),
            (await cookbooks.ListAsync(cancellationToken)).Select(cookbook => new RecipeCookbookResponse(cookbook.Id, cookbook.Name)).ToList());
    }

    /// <summary>
    /// Schedules the next check for when the schedule next fires, replacing any check scheduled before; none while
    /// the schedule is off. Saved with the caller's commit.
    /// </summary>
    private async Task ScheduleWeeklyCheckAsync(CancellationToken cancellationToken)
    {
        var state = await plannerSettings.GetScheduleAsync(cancellationToken);
        var next = weeklySchedule.NextScheduledStaging(await plannerSettings.GetPlannerAsync(cancellationToken), clock.GetLocalNow());
        state.WeeklyDueAt = next is { } at ? at.ToUniversalTime().ToWholeSecond() : null;
        await plannerSettings.SaveScheduleAsync(state, cancellationToken);
        if (state.WeeklyDueAt is { } due)
        {
            await messages.ScheduleAsync(new CheckWeeklySchedule(due), due);
        }
    }
}
