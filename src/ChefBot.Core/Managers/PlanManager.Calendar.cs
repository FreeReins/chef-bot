using ChefBot.Contracts.Messages;
using ChefBot.Core.Planning.Engines;
using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.Utilities;

namespace ChefBot.Core.Managers;

/// <content>The meal plan's calendar feed.</content>
internal sealed partial class PlanManager
{
    public async Task<CalendarFeedResponse> GetCalendarFeedAsync(Uri site, CancellationToken cancellationToken) =>
        Describe(await plannerSettings.GetCalendarFeedAsync(cancellationToken), site);

    public async Task<CalendarFeedResponse> StartCalendarFeedAsync(Uri site, CancellationToken cancellationToken)
    {
        var feed = new CalendarFeed { Token = CalendarEngine.NewToken(), CreatedAt = clock.GetUtcNow() };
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
            CalendarEngine.Matches(await plannerSettings.GetCalendarFeedAsync(cancellationToken), token),
            "There is no calendar at that address. Copy the address again from ChefBot's settings.");

        var weeks = await plans.ListOpenAsync(clock.Today().AddDays(-7), cancellationToken);
        var times = await plannerSettings.GetCalendarTimesAsync(cancellationToken);
        return calendar.Write(weeks.Where(plan => plan.Status == PlanStatus.Confirmed), site, clock.GetUtcNow(), times);
    }

    private static CalendarFeedResponse Describe(CalendarFeed feed, Uri site) => feed.Token.Length == 0
        ? new CalendarFeedResponse(null, null)
        : new CalendarFeedResponse(new Uri(site, $"api/calendar/{feed.Token}/meals.ics").AbsoluteUri, feed.CreatedAt);
}
