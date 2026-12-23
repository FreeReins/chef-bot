using System.Text.Json.Serialization;
using ChefBot.Contracts.Messages;

namespace ChefBot.Utilities;

/// <summary>
/// What ChefBot knows about one ingredient. Entries are loaded from config/ingredients.json. The lists turn a missing
/// or null value into an empty list: the build-time JSON reader passes null for a field the file leaves out.
/// </summary>
public sealed record CatalogEntry
{
    /// <summary>The shared name every alias maps to, for example "green onion".</summary>
    public required string Name { get; init; }

    /// <summary>Other names for the same ingredient, for example "scallion".</summary>
    public IReadOnlyList<string> Aliases { get; init => field = value ?? []; } = [];

    public IngredientGroup Group { get; init; } = IngredientGroup.Other;

    /// <summary>The store area the file names (its <c>area</c> field), or null to take the usual one for the group.</summary>
    [JsonPropertyName("area")]
    public StoreArea? ListedArea { get; init; }

    /// <summary>Roughly how long it keeps after purchase. Used to estimate expiration dates.</summary>
    public int? ShelfLifeDays { get; init; }

    /// <summary>Months (1-12) it is in season locally. Empty means it is never scored for season.</summary>
    public IReadOnlyList<int> SeasonMonths { get; init => field = value ?? []; } = [];

    /// <summary>
    /// True for things bought by the jar or bottle and kept in, such as salt or oil. When the pantry is short of one, it
    /// goes on a shopping list without an amount. Pantry stock of one with no amount counts as plenty and is left alone
    /// by cooking; stock with an amount is compared and used up like anything else.
    /// </summary>
    public bool PantryStaple { get; init; }

    /// <summary>True for what is never bought, such as water from the tap: it never goes on a shopping list.</summary>
    public bool NeverBought { get; init; }

    /// <summary>
    /// True when the entry's aliases are varieties rather than other spellings or forms of it, so "butternut squash"
    /// or "shallot" stays on the list under that name while still matching "winter squash" or "onion" for planning.
    /// </summary>
    public bool KeepSpecificName { get; init; }

    /// <summary>
    /// How much one whole item gives, for example 3 tbsp of juice from a lemon, so a measured amount can be bought as
    /// whole items. Null when it isn't known.
    /// </summary>
    public CatalogSize? Each { get; init; }
}
