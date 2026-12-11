using ChefBot.Contracts.Messages;
using ChefBot.Planning.Engines.Contracts;
using ChefBot.Planning.Extensions;
using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.Utilities;

namespace ChefBot.Planning.Mapping;

/// <summary>
/// Turns plans, their meals, alternatives, the ingredients view, plan styles and the planning and calendar settings
/// into responses, and plan style requests into what is saved.
/// </summary>
internal static class PlanMapping
{
    public static PlanResponse ToResponse(this MealPlan plan, IEnumerable<string> notes)
    {
        var meals = plan.Meals
            .OrderBy(meal => meal.Date ?? DateOnly.MaxValue)
            .ThenBy(meal => meal.Slot)
            .ThenBy(meal => meal.Title, StringComparer.OrdinalIgnoreCase)
            .Select(meal => meal.ToResponse())
            .ToList();

        var shopping = plan.ShoppingItems
            .OrderBy(item => item.IsPurchased)
            .ThenBy(item => item.Store, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.DisplayName, StringComparer.OrdinalIgnoreCase)
            .Select(item => new ShoppingItemResponse(
                item.Id, item.DisplayName, item.Quantity, item.Unit, item.Store, item.IsOptional, item.IsPurchased, item.PurchasedOn,
                item.ExtraAmounts.ToResponse(), item.OrInstead()))
            .ToList();

        return new PlanResponse(plan.Id, plan.WeekStart, plan.WeekStart.WeekEnd(), plan.Status, meals, shopping, plan.StyleName, notes.ToList());
    }

    public static PlanSummaryResponse ToSummary(this MealPlan plan) =>
        new(plan.Id, plan.WeekStart, plan.WeekStart.WeekEnd(), plan.Status, plan.StyleName);

    public static MealResponse ToResponse(this PlannedMeal meal) => new(
        meal.Id,
        meal.Date,
        meal.Date?.DayOfWeek.ToString(),
        meal.Slot,
        meal.Title,
        meal.RecipeId,
        meal.Status,
        meal.IsOptional,
        meal.IsLeftover,
        meal.Recipe?.IsSlowCooker ?? false,
        meal.Portions,
        meal.Ingredients.Select(ingredient => ingredient.DisplayName).Distinct().ToList(),
        meal.PortionsChosen);

    public static AlternativesResponse ToResponse(this Suggestions suggestions, PlannedMeal meal) => new(
        meal.ToResponse(),
        suggestions.Recipes.Select(alternative => new RecipeAlternative(
            alternative.Recipe.Id,
            alternative.Recipe.Name,
            alternative.Recipe.IsSlowCooker,
            alternative.Score,
            alternative.OnHand,
            alternative.ExpiringSoon,
            alternative.ToBuy)).ToList(),
        suggestions.Ideas.Select(idea => new CreativeMeal(
            idea.Title,
            idea.Parts.Select(part => new CreativeComponent(part.Name, part.Group, part.OnHand, part.ExpiresOn)).ToList())).ToList());

    public static IngredientsResponse ToResponse(this IngredientOverview overview, DateOnly today, int expiringSoonDays, IngredientCatalog catalog) => new(
        overview.Ingredients.Select(line => new IngredientLine(
            line.Name, line.Status, line.Quantity, line.Unit, line.Store, line.Group, line.ExpiresOn, line.IsOptional, line.UsedIn, line.ShoppingItemId, line.Area,
            line.ExtraAmounts.ToResponse(), line.OrInstead)).ToList(),
        overview.Pantry.Select(line => new PantryUseResponse(
            line.Item.ToResponse(today, expiringSoonDays, catalog),
            line.UsedByPlan,
            line.UsedFor.Select(meal => new PantryMealUse(meal.Id, meal.Title, meal.Date, meal.Slot)).ToList())).ToList());

    public static PlannerSettingsResponse ToResponse(this PlannerSettings settings, DateTimeOffset? nextStaging) => new(
        settings.People,
        settings.ScheduleEnabled,
        settings.ScheduleDay,
        settings.ScheduleTime,
        settings.MaxLeftoverDays,
        nextStaging,
        settings.IsSaved);

    public static CalendarTimesResponse ToResponse(this CalendarSettings times) => new(
        times.BreakfastTime, times.LunchTime, times.DinnerTime, times.MealMinutes, times.SlowCookerHours, times.IsSaved);

    /// <param name="style">The style.</param>
    /// <param name="saved">False for a starter style, which has no id until it is added.</param>
    public static PlanStyleDetails ToResponse(this PlanStyle style, bool saved = true) => new(
        saved ? style.Id : null,
        style.Name,
        style.Description,
        style.IsDefault,
        [.. style.CookingDays],
        style.LeftoverLunches,
        style.Breakfasts,
        style.Snacks,
        style.Sweets,
        style.Drinks,
        style.Rules.Select(rule => new PlanRuleDetails(rule.Limit, rule.Count, rule.Slot, rule.Match, [.. rule.Values], rule.Minutes, rule.Day)).ToList(),
        style.Favourites);

    /// <summary>
    /// The styles to save for a checked request, in its order. A style keeps its id when one with the same id, or else
    /// the same name, is already saved. Rule values are tidied, and only the fields a rule's kind uses are kept.
    /// </summary>
    public static List<PlanStyle> ToStyles(this IReadOnlyList<PlanStyleDetails> details, IReadOnlyList<PlanStyle> current) =>
        details.Select((style, index) =>
        {
            var name = style.Name.Trim();
            var match = current.FirstOrDefault(saved => saved.Id == style.Id)
                ?? current.FirstOrDefault(saved => string.Equals(saved.Name, name, StringComparison.OrdinalIgnoreCase));
            return new PlanStyle
            {
                Id = match?.Id ?? Guid.CreateVersion7(),
                Name = name,
                Description = style.Description?.Trim() ?? string.Empty,
                IsDefault = style.IsDefault,
                Position = index,
                CookingDays = (style.CookingDays ?? []).Distinct().Order().ToList(),
                LeftoverLunches = style.LeftoverLunches,
                Breakfasts = style.Breakfasts,
                Snacks = style.Snacks,
                Sweets = style.Sweets,
                Drinks = style.Drinks,
                Favourites = style.Favourites,
                Rules = (style.Rules ?? []).Select(rule => new PlanRule
                {
                    Limit = rule.Limit,
                    Count = rule.Limit == RuleLimit.None ? 0 : rule.Count,
                    Slot = rule.Slot,
                    Match = rule.Match,
                    Values = rule.Match switch
                    {
                        RecipeMatchKind.Tag or RecipeMatchKind.Ingredient =>
                            (rule.Values ?? []).Select(value => value.Trim()).Where(value => value.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
                        RecipeMatchKind.Cookbook => (rule.Values ?? []).Select(value => Guid.Parse(value).ToString()).Distinct().ToList(),
                        _ => [],
                    },
                    Minutes = rule.Match == RecipeMatchKind.ReadyWithin ? rule.Minutes : null,
                    Day = rule.Day,
                }).ToList(),
            };
        }).ToList();
}
