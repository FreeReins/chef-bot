using System.Text.Json;
using System.Text.Json.Serialization;
using ChefBot.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.ResourceAccess.Persistence;

/// <summary>
/// The conversions the generated entity mapping uses for columns that aren't a plain copy: JSON columns, and the
/// achievement key. Each pair reads the column into the contract's shape and writes it back.
/// </summary>
// partial only because the JSON source generator needs the classes around its contexts to be partial.
internal static partial class MappingConverters
{
    /// <summary>The <see cref="AchievementUnlockEntity.Key"/> of a chef rank.</summary>
    public const string RankKey = "Rank";

    public static AchievementKind? ReadAchievementKey(string key) => key == RankKey ? null : Enum.Parse<AchievementKind>(key);

    public static string WriteAchievementKey(AchievementKind? kind) => kind?.ToString() ?? RankKey;

    public static List<ShoppingAmount> ReadAmounts(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        return JsonSerializer.Deserialize(json, AmountJson.Default.ListShoppingAmount) ?? [];
    }

    public static string WriteAmounts(List<ShoppingAmount> amounts) => JsonSerializer.Serialize(amounts, AmountJson.Default.ListShoppingAmount);

    public static List<PlanRule> ReadRules(string json) => JsonSerializer.Deserialize(json, RuleJson.Default.ListPlanRule) ?? [];

    public static string WriteRules(List<PlanRule> rules) => JsonSerializer.Serialize(rules, RuleJson.Default.ListPlanRule);

    public static List<SuggestedChange> ReadChanges(string json) => JsonSerializer.Deserialize(json, ChangeJson.Default.ListSuggestedChange) ?? [];

    public static string WriteChanges(List<SuggestedChange> changes) => JsonSerializer.Serialize(changes, ChangeJson.Default.ListSuggestedChange);

    public static RecipeText? ReadRecipeText(string? json) =>
        string.IsNullOrWhiteSpace(json) ? null : JsonSerializer.Deserialize(json, RecipeTextJson.Default.RecipeText);

    public static string? WriteRecipeText(RecipeText? recipe) =>
        recipe is null ? null : JsonSerializer.Serialize(recipe, RecipeTextJson.Default.RecipeText);

    /// <summary>The JSON shape of a shopping line's extra amounts, as stored in its row, made at build time.</summary>
    [JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
    [JsonSerializable(typeof(List<ShoppingAmount>))]
    private sealed partial class AmountJson : JsonSerializerContext;

    /// <summary>The JSON shape of a plan style's rules, as stored in its row, made at build time.</summary>
    [JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
    [JsonSerializable(typeof(List<PlanRule>))]
    private sealed partial class RuleJson : JsonSerializerContext;

    /// <summary>The JSON shape of a suggestion's changes, as stored in its row, made at build time.</summary>
    [JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
    [JsonSerializable(typeof(List<SuggestedChange>))]
    private sealed partial class ChangeJson : JsonSerializerContext;

    /// <summary>The JSON shape of a recipe a feed staged, as stored in its row, made at build time.</summary>
    [JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
    [JsonSerializable(typeof(RecipeText))]
    private sealed partial class RecipeTextJson : JsonSerializerContext;
}
