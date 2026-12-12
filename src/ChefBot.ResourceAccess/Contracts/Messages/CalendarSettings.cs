using Castaway;

namespace ChefBot.ResourceAccess.Contracts.Messages;

/// <summary>When meals appear in the calendar feed. Times are local, as HH:mm. Admins change them.</summary>
public sealed class CalendarSettings
{
    public string BreakfastTime { get; set; } = "08:00";

    public string LunchTime { get; set; } = "12:30";

    public string DinnerTime { get; set; } = "18:30";

    /// <summary>How long each meal's event lasts.</summary>
    public int MealMinutes { get; set; } = 45;

    /// <summary>How long before a slow cooker dinner its reminder to start the slow cooker goes off. Zero for none.</summary>
    public int SlowCookerHours { get; set; } = 8;

    /// <summary>False until these are first saved: until then they are the defaults. Not stored itself: true for any read from the row.</summary>
    [MapValue(true)]
    public bool IsSaved { get; set; }
}
