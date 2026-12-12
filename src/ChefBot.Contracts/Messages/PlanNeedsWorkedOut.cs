using Wolverine.Attributes;

namespace ChefBot.Contracts.Messages;

/// <summary>
/// Event: Planning worked out what the plan covering a reminder's day still needs, so the reminder can be worded and
/// delivered. Follows <see cref="SendReminder"/>.
/// </summary>
/// <param name="Type">Which reminder, as in <see cref="SendReminder.Type"/>.</param>
/// <param name="On">The day the reminder is for.</param>
/// <param name="IngredientKeys">
/// The catalog keys of the ingredients the plan's meals still to be cooked need, each once. Empty when there is no plan.
/// </param>
[MessageIdentity("chefbot.plan-needs-worked-out.v1")]
public sealed record PlanNeedsWorkedOut(string Type, DateOnly On, IReadOnlyList<string> IngredientKeys);
