using Wolverine.Attributes;

namespace ChefBot.Contracts.Messages;

/// <summary>
/// Event: a recipe feed was added, removed or checked, or a recipe one staged was added to the library or dismissed.
/// </summary>
[MessageIdentity("chefbot.recipe-feeds-changed.v1")]
public sealed record RecipeFeedsChanged;
