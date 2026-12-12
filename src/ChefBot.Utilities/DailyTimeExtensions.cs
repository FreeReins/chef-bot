using System.Globalization;
using ChefBot.Contracts;

namespace ChefBot.Utilities;

/// <summary>For jobs that run once a day at a local time written as HH:mm.</summary>
public static class DailyTimeExtensions
{
    /// <exception cref="RuleViolationException">The text isn't a time of day.</exception>
    public static TimeOnly ParseDailyTime(this string? text)
    {
        Rule.Require(
            TimeOnly.TryParseExact(text?.Trim(), "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time),
            "Times must be written as HH:mm, for example 07:30.");
        return time;
    }

    /// <summary>The time of day in <paramref name="text"/>, or <paramref name="fallback"/> when it isn't a valid HH:mm.</summary>
    public static TimeOnly ParseDailyTimeOr(this string? text, TimeOnly fallback) =>
        TimeOnly.TryParseExact(text, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ? parsed : fallback;

    /// <summary>A time of day in its saved form, HH:mm.</summary>
    /// <exception cref="RuleViolationException">The text isn't a time of day.</exception>
    public static string ToSavedDailyTime(this string? text) => text.ParseDailyTime().ToDailyTime();

    public static string ToDailyTime(this TimeOnly time) => time.ToString("HH:mm", CultureInfo.InvariantCulture);

    /// <summary>True when today's run hasn't happened yet and its time has come.</summary>
    /// <param name="time">The time of day to run at, as HH:mm.</param>
    /// <param name="lastRunOn">The date of the last run.</param>
    /// <param name="localNow">The current local time.</param>
    public static bool IsDailyRunDue(this string time, DateOnly? lastRunOn, DateTimeOffset localNow)
    {
        var today = DateOnly.FromDateTime(localNow.DateTime);
        return lastRunOn != today && TimeOnly.FromDateTime(localNow.DateTime) >= time.ParseDailyTime();
    }

    /// <summary>
    /// When to look next: now, if today's run is due; otherwise the next time the clock reaches <paramref name="time"/>
    /// (later today, or tomorrow), in UTC and to the whole second so it matches itself once saved.
    /// </summary>
    /// <param name="time">The time of day to run at, as HH:mm.</param>
    /// <param name="lastRunOn">The date of the last run.</param>
    /// <param name="utcNow">The current time.</param>
    /// <param name="zone">The household's time zone, which <paramref name="time"/> is in.</param>
    public static DateTimeOffset NextDailyCheck(this string time, DateOnly? lastRunOn, DateTimeOffset utcNow, TimeZoneInfo zone)
    {
        var localNow = TimeZoneInfo.ConvertTime(utcNow, zone);
        if (time.IsDailyRunDue(lastRunOn, localNow))
        {
            return utcNow.ToWholeSecond();
        }

        var today = DateOnly.FromDateTime(localNow.DateTime);
        var at = time.ParseDailyTime();
        var day = lastRunOn != today && TimeOnly.FromDateTime(localNow.DateTime) < at ? today : today.AddDays(1);
        var local = day.ToDateTime(at);
        return new DateTimeOffset(local, zone.GetUtcOffset(local)).ToUniversalTime().ToWholeSecond();
    }

    /// <summary>A time cut to the whole second, so it survives a round trip through the database unchanged.</summary>
    public static DateTimeOffset ToWholeSecond(this DateTimeOffset value) => new(value.Ticks - (value.Ticks % TimeSpan.TicksPerSecond), value.Offset);
}
