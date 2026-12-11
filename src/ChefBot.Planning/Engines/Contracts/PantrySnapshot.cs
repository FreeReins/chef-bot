using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.Planning.Engines.Contracts;

/// <summary>
/// A read-only view of the pantry on one day, made with <see cref="Extensions.PantrySnapshotExtensions.ToPantrySnapshot"/>.
/// Expired items are left out, so planning and shopping never count on food that has gone off.
/// </summary>
/// <param name="Usable">Everything that hasn't expired.</param>
/// <param name="ByKey">The usable items by ingredient key, used when amounts matter.</param>
/// <param name="EarliestExpiry">The soonest expiration date of the usable items for each match name, null when none has one.</param>
/// <param name="Today">The day the pantry is seen on.</param>
/// <param name="ExpiringSoonDays">Items with this many days left or fewer are expiring soon.</param>
internal sealed record PantrySnapshot(
    IReadOnlyList<PantryItem> Usable,
    ILookup<string, PantryItem> ByKey,
    IReadOnlyDictionary<string, DateOnly?> EarliestExpiry,
    DateOnly Today,
    int ExpiringSoonDays);
