using Castaway;
using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.ResourceAccess.Persistence;

// Settings: one row, with Id 1.
[MapsTo(typeof(CalendarSettings))]
internal sealed class CalendarSettingsEntity
{
    [MapIgnore]
    public int Id { get; set; } = 1;

    public string BreakfastTime { get; set; } = string.Empty;

    public string LunchTime { get; set; } = string.Empty;

    public string DinnerTime { get; set; } = string.Empty;

    public int MealMinutes { get; set; }

    public int SlowCookerHours { get; set; }
}
