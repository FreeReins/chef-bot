using ChefBot.Planning.Engines.Contracts;
using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.Utilities;

namespace ChefBot.Planning.Extensions;

internal static class PantrySnapshotExtensions
{
    private static readonly PantrySnapshot Nothing = Array.Empty<PantryItem>().ToPantrySnapshot(DateOnly.MinValue, 0);

    extension(PantrySnapshot)
    {
        /// <summary>A pantry with nothing in it.</summary>
        public static PantrySnapshot Empty => Nothing;
    }

    /// <summary>
    /// The pantry as it is on <paramref name="today"/>, leaving out what has expired and what was set to nothing left.
    /// </summary>
    public static PantrySnapshot ToPantrySnapshot(this IEnumerable<PantryItem> items, DateOnly today, int expiringSoonDays)
    {
        var usable = items.Where(item => !item.IsExpired(today) && item.Quantity is not (<= 0m)).ToList();
        var earliest = new Dictionary<string, DateOnly?>(StringComparer.Ordinal);
        foreach (var item in usable)
        {
            var name = item.MatchName();
            if (!earliest.TryGetValue(name, out var known) || IsEarlier(item.ExpiresOn, known))
            {
                earliest[name] = item.ExpiresOn;
            }
        }

        return new PantrySnapshot(usable, usable.ToLookup(item => item.Key, StringComparer.Ordinal), earliest, today, expiringSoonDays);
    }

    /// <summary>True when something matching this name is on hand. See <see cref="IngredientRefExtensions.MatchName"/>.</summary>
    public static bool Has(this PantrySnapshot pantry, string matchName) => pantry.EarliestExpiry.ContainsKey(matchName);

    /// <summary>The soonest expiration date among matching items, if any has one.</summary>
    public static DateOnly? ExpiryOf(this PantrySnapshot pantry, string matchName) => pantry.EarliestExpiry.GetValueOrDefault(matchName);

    public static int? DaysLeft(this PantrySnapshot pantry, string matchName) =>
        pantry.ExpiryOf(matchName) is DateOnly date ? date.DayNumber - pantry.Today.DayNumber : null;

    public static bool ExpiresSoon(this PantrySnapshot pantry, string matchName) =>
        pantry.DaysLeft(matchName) is int days && days <= pantry.ExpiringSoonDays;

    /// <summary>Usable items with exactly this key, used when amounts matter.</summary>
    public static IReadOnlyList<PantryItem> WithKey(this PantrySnapshot pantry, string key) => pantry.ByKey[key].ToList();

    private static bool IsEarlier(DateOnly? candidate, DateOnly? known) =>
        candidate is DateOnly date && (known is not DateOnly existing || date < existing);
}
