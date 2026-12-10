using Wolverine.Attributes;

namespace ChefBot.Contracts.Messages;

/// <summary>
/// Event: the planning settings changed (the advanced ones, or how many people plans are for and how long leftovers
/// keep), so the open plans' leftovers, sizes and shopping lists may be out of date.
/// </summary>
[MessageIdentity("chefbot.planning-settings-changed.v1")]
public sealed record PlanningSettingsChanged;
