using ChefBot.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;
using ChefBot.Utilities;

namespace ChefBot.Planning.Engines;

/// <summary>
/// Checks on plans and their meals (staging a week, adding, replacing and moving meals), plan styles, and the
/// planning and calendar settings.
/// </summary>
internal sealed class PlanValidationEngine(IPlanAccess plans, IRecipeAccess recipes, ICookbookAccess cookbooks)
{
    /// <summary>The most servings a meal added from a recipe's page can be made for.</summary>
    public const int MaxServings = 50;

    private const int MaxPlanStyles = 20;

    private const int MaxPlanStyleName = 60;

    private const int MaxPlanRules = 10;

    /// <summary>The most snacks, sweets or drinks a style plans, and the most meals a rule counts.</summary>
    private const int MaxExtras = 7;

    /// <summary>The longest time a "ready within" rule allows: ten hours.</summary>
    private const int MaxRuleMinutes = 600;

    public async Task<MealPlan> PlanAsync(Guid id, CancellationToken cancellationToken) =>
        (await plans.FindAsync(id, cancellationToken)).OrNotFound($"There is no meal plan with id {id}.");

    public async Task<Recipe> RecipeAsync(Guid id, CancellationToken cancellationToken) =>
        (await recipes.FindAsync(id, cancellationToken)).OrNotFound($"There is no recipe with id {id}.");

    public PlannedMeal Meal(MealPlan plan, Guid mealId) =>
        plan.Meals.FirstOrDefault(meal => meal.Id == mealId)
            .OrNotFound($"This plan has no meal with id {mealId}.");

    /// <summary>Checks a week can be staged, and returns the plan it would replace, if any.</summary>
    public async Task<MealPlan?> WeekToStageAsync(DateOnly weekStart, bool replace, CancellationToken cancellationToken)
    {
        Rule.Require(weekStart.DayOfWeek == DayOfWeek.Sunday, "A plan's week must start on a Sunday.");

        var existing = await plans.FindByWeekAsync(weekStart, cancellationToken);
        Rule.NoConflict(
            existing is { Status: PlanStatus.Confirmed } && !replace,
            $"The week of {weekStart:yyyy-MM-dd} is already confirmed. Pass replace to start it over.");

        return existing;
    }

    public void CanBePlanned(Recipe recipe)
    {
        Rule.Require(!recipe.IsArchived, $"{recipe.Name} has been archived and can't be planned.");
    }

    public void ReplaceRequest(ReplaceMealRequest request)
    {
        Rule.Require(
            request is { RecipeId: not null, Custom: null } or { RecipeId: null, Custom: not null },
            "Send either recipeId or custom, but not both.");
    }

    /// <summary>
    /// Checks a recipe can be added to a week: the week starts on a Sunday, the day falls inside it, only snacks,
    /// sweets and drinks go without a day, and the servings are sensible.
    /// </summary>
    public void AddMeal(AddMealRequest request)
    {
        Rule.Require(request.WeekStart.DayOfWeek == DayOfWeek.Sunday, "A plan's week must start on a Sunday.");

        Rule.Require(Enum.IsDefined(request.Slot), "Choose which meal to add it as: breakfast, lunch, dinner, snack, sweet or drink.");

        Rule.Require(
            request.Date is not null || request.Slot is not (MealSlot.Breakfast or MealSlot.Lunch or MealSlot.Dinner),
            $"Choose a day for this {request.Slot.ToString().ToLowerInvariant()}.");

        Rule.Require(
            request.Date is not (DateOnly date) || date >= request.WeekStart && date <= request.WeekStart.WeekEnd(),
            "Choose a day inside the plan's week.");

        Rule.Require(request.Servings is not (< 1 or > MaxServings), $"Make it for between 1 and {MaxServings} servings.");
    }

    /// <summary>Checks the meal a recipe is swapped in for is the one in the chosen slot, and returns it.</summary>
    public PlannedMeal MealToReplace(MealPlan plan, Guid mealId, AddMealRequest request)
    {
        var meal = Meal(plan, mealId);
        Rule.NoConflict(
            meal.Slot != request.Slot || meal.Date != request.Date,
            $"{meal.Title} has moved since you chose it. Look at the plan again and choose where to add the recipe.");

        return meal;
    }

    public void CustomMeal(string? title, IReadOnlyCollection<PlannedMealIngredient> ingredients)
    {
        Rule.Require(
            !string.IsNullOrWhiteSpace(title) && ingredients.Count != 0,
            "A custom meal needs a title and at least one ingredient.");
    }

    /// <summary>
    /// Checks a meal can move to <paramref name="date"/>: it is a planned dinner, breakfast or lunch of its own (leftovers
    /// follow their dinner), the day is in the plan's week, and a meal it would swap with isn't cooked or skipped yet.
    /// </summary>
    public void CanMove(MealPlan plan, PlannedMeal meal, DateOnly date)
    {
        Rule.Require(meal.Date is not null, $"{meal.Title} can be made on any day, so it has no day to move.");

        Rule.Require(!meal.IsLeftover, "Leftover lunches follow their dinner. Move the dinner instead.");

        Rule.NoConflict(
            meal.Status != MealStatus.Planned,
            $"{meal.Title} is already marked as {meal.Status.ToString().ToLowerInvariant()}. Undo that first to move it.");

        Rule.Require(
            date >= plan.WeekStart && date <= plan.WeekStart.WeekEnd(),
            "Meals can only move to another day of the same week.");

        var other = plan.Meals.FirstOrDefault(other => other.Id != meal.Id && other.Slot == meal.Slot && other.Date == date && !other.IsLeftover);
        Rule.NoConflict(
            other is not null && other.Status != MealStatus.Planned,
            $"{other?.Title} on that day is already marked as {other?.Status.ToString().ToLowerInvariant()}, so the two can't swap.");
    }

    /// <summary>
    /// Checks a new list of plan styles: each has a name of its own, plans something, has counts the week can hold,
    /// and has rules that say what they look for. When no style is marked as the default, the first one becomes it.
    /// </summary>
    public IReadOnlyList<PlanStyleDetails> PlanStyles(IReadOnlyList<PlanStyleDetails>? styles)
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
    public PlanStyle? StyleWithId(IReadOnlyList<PlanStyle> styles, IReadOnlyList<PlanStyle> starters, Guid? id)
    {
        if (id is not Guid wanted)
        {
            return null;
        }

        return styles.Concat(starters).FirstOrDefault(style => style.Id == wanted)
            .OrNotFound("That plan style no longer exists. Reload the page and choose another.");
    }

    /// <summary>
    /// Checks that the plan styles' cookbook rules name cookbooks that exist, so a rule never quietly matches nothing.
    /// </summary>
    public async Task CookbookRulesAsync(IReadOnlyList<PlanStyleDetails> styles, CancellationToken cancellationToken)
    {
        var named = styles.SelectMany(style => style.Rules ?? [])
            .Where(rule => rule.Match == RecipeMatchKind.Cookbook)
            .SelectMany(rule => rule.Values ?? [])
            .ToList();
        if (named.Count == 0)
        {
            return;
        }

        var known = (await cookbooks.ListAsync(cancellationToken)).Select(cookbook => cookbook.Id.ToString()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Rule.Found(
            named.All(value => known.Contains(value.Trim())),
            "A cookbook rule names a cookbook that no longer exists. Reload the page and choose another.");
    }

    /// <summary>The planning settings to save: people, the weekly schedule and leftovers.</summary>
    public PlannerSettings Planning(PlannerSettingsRequest request)
    {
        Rule.Require(request.People is not (< 1 or > 20), "Plan for between 1 and 20 people.");

        Rule.Require(Enum.IsDefined(request.ScheduleDay), "Choose a day of the week for the weekly plan.");

        Rule.Require(
            request.MaxLeftoverDays is not (< 0 or > PlannerSettings.LongestLeftoverDays),
            "Leftovers can keep for between 0 and 4 days. Zero plans no leftover lunches.");

        return new PlannerSettings
        {
            People = request.People,
            ScheduleEnabled = request.ScheduleEnabled,
            ScheduleDay = request.ScheduleDay,
            ScheduleTime = request.ScheduleTime.ToSavedDailyTime(),
            MaxLeftoverDays = request.MaxLeftoverDays,
        };
    }

    /// <summary>The calendar feed's meal times to save.</summary>
    public CalendarSettings CalendarTimes(CalendarTimesRequest request)
    {
        Rule.Require(request.MealMinutes is not (< 5 or > 240), "A meal's calendar event can last between 5 and 240 minutes.");

        Rule.Require(
            request.SlowCookerHours is not (< 0 or > 12),
            "The slow cooker reminder can go off between 0 and 12 hours before dinner. Zero turns it off.");

        return new CalendarSettings
        {
            BreakfastTime = request.BreakfastTime.ToSavedDailyTime(),
            LunchTime = request.LunchTime.ToSavedDailyTime(),
            DinnerTime = request.DinnerTime.ToSavedDailyTime(),
            MealMinutes = request.MealMinutes,
            SlowCookerHours = request.SlowCookerHours,
        };
    }
}
