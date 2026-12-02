using ChefBot.Core.Managers.Contracts.Messages;
using ChefBot.Core.ResourceAccess.Contracts.Messages;
using ChefBot.Core.Utilities;

namespace ChefBot.Core.Engines;

/// <content>Checks on plan styles and their rules.</content>
internal sealed partial class ValidationEngine
{
    /// <summary>
    /// Checks a new list of plan styles: each has a name of its own, plans something, has counts the week can hold,
    /// and has rules that say what they look for. When no style is marked as the default, the first one becomes it.
    /// </summary>
    public static IReadOnlyList<PlanStyleDetails> PlanStyles(IReadOnlyList<PlanStyleDetails>? styles)
    {
        var list = styles ?? [];
        Rule.Require(list.Count <= MaxPlanStyles, $"Keep to {MaxPlanStyles} plan styles or fewer.");

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var style in list)
        {
            var name = style.Name?.Trim() ?? string.Empty;
            Rule.Require(name.Length != 0, "Every plan style needs a name.");

            Rule.Require(name.Length <= MaxPlanStyleName, $"Keep plan style names to {MaxPlanStyleName} characters or fewer.");

            Rule.Require(names.Add(name), $"There are two plan styles called {name}. Give each one its own name.");

            PlanStyle(name, style);
        }

        Rule.Require(
            list.Count(style => style.IsDefault) <= 1,
            "Only one plan style can be the default. Choose one and untick the others.");

        return list.Count > 0 && !list.Any(style => style.IsDefault)
            ? [list[0] with { IsDefault = true }, .. list.Skip(1)]
            : list;
    }

    private static void PlanStyle(string name, PlanStyleDetails style)
    {
        var days = style.CookingDays ?? [];
        Rule.Require(
            days.All(day => Enum.IsDefined(day)) && days.Distinct().Count() == days.Count,
            $"{name} lists a cooking day twice. Choose each day once.");

        Rule.Require(style.Breakfasts is not (< 0 or > 5), $"{name} can plan 0 to 5 different breakfasts, one per weekday at most.");

        Rule.Require(
            new[] { style.Snacks, style.Sweets, style.Drinks }.All(count => count is >= 0 and <= MaxExtras),
            $"{name} can plan 0 to {MaxExtras} each of snacks, sweets and drinks.");

        Rule.Require(
            days.Count + style.Breakfasts + style.Snacks + style.Sweets + style.Drinks != 0,
            $"{name} doesn't plan anything. Choose some cooking days, or some breakfasts, snacks, sweets or drinks.");

        var rules = style.Rules ?? [];
        Rule.Require(rules.Count <= MaxPlanRules, $"{name} has more than {MaxPlanRules} rules. Remove some.");

        foreach (var rule in rules)
        {
            PlanRule(name, rule);
        }
    }

    private static void PlanRule(string name, PlanRuleDetails rule)
    {
        Rule.Require(
            Enum.IsDefined(rule.Limit) && Enum.IsDefined(rule.Match) && (rule.Slot is not ({ } slot) || Enum.IsDefined(slot)),
            $"{name} has a rule ChefBot doesn't understand. Remove it and add it again.");

        Rule.Require(
            rule.Slot is not null || rule.Limit == RuleLimit.None,
            $"{name} has a rule for every kind of meal that isn't \"no meals\". Choose a kind of meal, such as dinners, for counted rules.");

        Rule.Require(
            rule.Slot != MealSlot.Lunch,
            $"{name} has a rule for lunches, but lunches are leftovers of dinners. Make it a rule for dinners instead.");

        Rule.Require(
            rule.Limit == RuleLimit.None || rule.Count is not (< 0 or > MaxExtras),
            $"{name} has a rule counting {rule.Count} meals. Use a number from 0 to {MaxExtras}.");

        var what = rule.Match == RecipeMatchKind.Tag ? "tag" : "ingredient";
        Rule.Require(
            rule.Match is not (RecipeMatchKind.Tag or RecipeMatchKind.Ingredient) || (rule.Values ?? []).Any(value => !string.IsNullOrWhiteSpace(value)),
            $"{name} has a rule that needs at least one {what}. Type one, or remove the rule.");

        Rule.Require(
            rule.Match != RecipeMatchKind.Cookbook || (rule.Values ?? []).Count != 0 && (rule.Values ?? []).All(value => Guid.TryParse(value, out _)),
            $"{name} has a cookbook rule without a cookbook. Choose one, or remove the rule.");

        Rule.Require(
            rule.Match != RecipeMatchKind.ReadyWithin || rule.Minutes is > 0 and <= MaxRuleMinutes,
            $"{name} has a time rule without a sensible number of minutes. Use a number from 1 to {MaxRuleMinutes}.");

        Rule.Require(
            rule.Day is null || rule.Slot == MealSlot.Dinner && rule.Limit is not (RuleLimit.AtMost or RuleLimit.None) && Enum.IsDefined(rule.Day.Value),
            $"{name} has a rule with a day that isn't for dinners. Only \"at least\" and \"exactly\" dinner rules can choose a day.");
    }

    /// <summary>The household's style with this id, or null to use the default.</summary>
    public static PlanStyle? StyleWithId(IReadOnlyList<PlanStyle> styles, IReadOnlyList<PlanStyle> starters, Guid? id) =>
        id is not Guid wanted
            ? null
            : styles.Concat(starters).FirstOrDefault(style => style.Id == wanted)
              .OrNotFound("That plan style no longer exists. Reload the page and choose another.");
}
