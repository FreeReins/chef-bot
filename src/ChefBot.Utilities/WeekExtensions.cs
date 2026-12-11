namespace ChefBot.Utilities;

/// <summary>The shape of a planning week, which runs Sunday to Saturday.</summary>
public static class WeekExtensions
{
    private static readonly IReadOnlyList<DayOfWeek> MondayToFriday =
        [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday];

    extension(DayOfWeek)
    {
        /// <summary>Monday to Friday, in order.</summary>
        public static IReadOnlyList<DayOfWeek> Weekdays => MondayToFriday;
    }

    /// <summary>The Sunday starting the next week to plan: today if it is Sunday, otherwise the coming one.</summary>
    public static DateOnly UpcomingWeekStart(this DateOnly today) =>
        today.AddDays((7 - (int)today.DayOfWeek) % 7);

    public static DateOnly DateFor(this DateOnly weekStart, DayOfWeek day) => weekStart.AddDays((int)day);

    public static DateOnly WeekEnd(this DateOnly weekStart) => weekStart.AddDays(6);
}
