using ChefBot.Contracts.Messages;
using ChefBot.Core.Planning.Engines;
using ChefBot.Core.Planning.Mapping;
using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;

namespace ChefBot.Core.Managers;

/// <content>Adding a recipe to a plan from its page. The leftovers and shopping list catch up through <see cref="MealAdded"/>.</content>
internal sealed partial class PlanManager
{
    public async Task<PlanResponse> AddMealAsync(AddMealRequest request, CancellationToken cancellationToken)
    {
        PlanValidationEngine.AddMeal(request);
        using var _ = await writeLock.AcquireAsync(cancellationToken);
        var recipe = await validation.RecipeAsync(request.RecipeId, cancellationToken);
        PlanValidationEngine.CanBePlanned(recipe);

        var plan = await plans.FindByWeekAsync(request.WeekStart, cancellationToken);
        var notes = new List<string>();
        if (plan is null)
        {
            var people = (await plannerSettings.GetPlannerAsync(cancellationToken)).People;
            plan = MealPlacement.EmptyPlan(request.WeekStart, await StyleAsync(null, cancellationToken), people, clock.GetUtcNow());
            notes.Add($"Started a plan for the week of {request.WeekStart:MMMM d}.");
        }

        PlannedMeal meal;
        if (request.Replaces is Guid replaces)
        {
            meal = PlanValidationEngine.MealToReplace(plan, replaces, request);
            MealPlacement.UseRecipe(meal, recipe, plan.People);
            MealPlacement.ChoosePortions(meal, request.Servings);
        }
        else
        {
            meal = MealPlacement.AddRecipe(plan, recipe, request.Date, request.Slot, request.Servings);
        }

        await plans.SaveAsync(plan, cancellationToken);
        await messages.CommitAsync(cancellationToken, new MealAdded(plan.Id, meal.Id));
        return plan.ToResponse(notes);
    }

    public async Task<bool> CatchUpAsync(Guid planId, CancellationToken cancellationToken)
    {
        using var _ = await writeLock.AcquireAsync(cancellationToken);
        if (await plans.FindAsync(planId, cancellationToken) is not { } plan)
        {
            return false;
        }

        await ReconcileAsync(plan, await SnapshotAsync(cancellationToken), cancellationToken);
        await messages.CommitAsync(cancellationToken);
        return true;
    }
}
