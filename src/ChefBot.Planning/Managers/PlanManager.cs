using ChefBot.Contracts.Messages;
using ChefBot.Contracts.Services;
using ChefBot.Engines;
using ChefBot.Planning.Engines;
using ChefBot.Planning.Engines.Contracts;
using ChefBot.Planning.Extensions;
using ChefBot.Planning.Mapping;
using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Services;
using ChefBot.Utilities;

namespace ChefBot.Planning.Managers;

/// <inheritdoc cref="IPlanManager"/>
/// <remarks>
/// Every change ends in <see cref="ReconcileAsync"/>, so leftover lunches and the shopping list always follow the
/// meals and the pantry. Adding a recipe leaves that to <see cref="CatchUpAsync"/>, run in the background. Changes run one at a time (<see cref="PlanWriteLock"/>).
/// </remarks>
internal sealed class PlanManager(
    IPlanAccess plans,
    IPantryAccess pantry,
    IAdvancedSettingsAccess advancedSettings,
    IPlannerSettingsAccess plannerSettings,
    IShoppingSettingsAccess shoppingSettings,
    IFavouriteAccess favourites,
    IMessageAccess messages,
    PlanningEngine planning,
    MealPlacementEngine mealPlacement,
    ShoppingEngine shopping,
    IngredientEngine ingredientEngine,
    ValidationEngine validation,
    PlanValidationEngine planValidation,
    Purchases purchases,
    PlanInputs inputs,
    PlanWriteLock writeLock,
    TimeProvider clock) : IPlanManager
{
    public async Task<PlanResponse> StageAsync(StagePlanRequest request, CancellationToken cancellationToken)
    {
        var style = await inputs.StyleAsync(request.StyleId, cancellationToken);
        var week = request.WeekStart ?? clock.Today().UpcomingWeekStart();
        return await StageAsync(week, request.Replace, favorPantry: false, "manual", style, request.Keep ?? [], cancellationToken);
    }

    public async Task<PlanResponse> RegenerateFromPantryAsync(Guid planId, CancellationToken cancellationToken)
    {
        var plan = await planValidation.PlanAsync(planId, cancellationToken);
        var style = await inputs.StyleNamedAsync(plan.StyleName, cancellationToken);
        return await StageAsync(plan.WeekStart, replace: true, favorPantry: true, "regenerate", style, [], cancellationToken);
    }

    public async Task ClearAsync(Guid planId, CancellationToken cancellationToken)
    {
        using var _ = await writeLock.AcquireAsync(cancellationToken);
        var plan = await planValidation.PlanAsync(planId, cancellationToken);
        await plans.RemoveAsync(plan.Id, cancellationToken);
        await messages.CommitAsync(cancellationToken, new PlanCleared(plan.Id));
    }

    public async Task<PlanResponse> ConfirmAsync(Guid planId, CancellationToken cancellationToken)
    {
        using var _ = await writeLock.AcquireAsync(cancellationToken);
        var plan = await planValidation.PlanAsync(planId, cancellationToken);
        plan.Status = PlanStatus.Confirmed;
        await plans.SaveAsync(plan, cancellationToken);
        await messages.CommitAsync(cancellationToken, new PlanConfirmed(plan.Id));
        return plan.ToResponse([]);
    }

    public async Task<PlanResponse> RefreshAsync(Guid planId, CancellationToken cancellationToken)
    {
        using var _ = await writeLock.AcquireAsync(cancellationToken);
        var plan = await planValidation.PlanAsync(planId, cancellationToken);
        await ReconcileAsync(plan, await inputs.SnapshotAsync(cancellationToken), cancellationToken);
        await messages.CommitAsync(cancellationToken);
        return plan.ToResponse([]);
    }

    public async Task RefreshOpenPlansAsync(CancellationToken cancellationToken)
    {
        using var _ = await writeLock.AcquireAsync(cancellationToken);
        await ReconcileOpenPlansAsync(await shoppingSettings.ListStoresAsync(cancellationToken), changed: null, cancellationToken);
        await messages.CommitAsync(cancellationToken);
    }

    public async Task StageScheduledWeekAsync(DateOnly weekStart, CancellationToken cancellationToken)
    {
        var existing = await plans.FindByWeekAsync(weekStart, cancellationToken);
        if (existing is null)
        {
            var style = await inputs.StyleAsync(id: null, cancellationToken);
            await StageAsync(weekStart, replace: false, favorPantry: false, "schedule", style, [], cancellationToken);
        }
    }

    public async Task<PlanResponse> ReplaceMealAsync(Guid planId, Guid mealId, ReplaceMealRequest request, CancellationToken cancellationToken)
    {
        PlanValidationEngine.ReplaceRequest(request);
        using var _ = await writeLock.AcquireAsync(cancellationToken);
        var plan = await planValidation.PlanAsync(planId, cancellationToken);
        var meal = PlanValidationEngine.Meal(plan, mealId);

        if (request.RecipeId is Guid recipeId)
        {
            var recipe = await validation.RecipeAsync(recipeId, cancellationToken);
            PlanValidationEngine.CanBePlanned(recipe);
            mealPlacement.UseRecipe(meal, recipe, plan.People);
        }
        else
        {
            var ingredients = ingredientEngine.ToMealIngredients(request.Custom!.Ingredients);
            PlanValidationEngine.CustomMeal(request.Custom.Title, ingredients);
            mealPlacement.UseCustom(meal, request.Custom.Title.Trim(), ingredients, plan.People);
        }

        await ReconcileAsync(plan, await inputs.SnapshotAsync(cancellationToken), cancellationToken);
        await messages.CommitAsync(cancellationToken);
        return plan.ToResponse([]);
    }

    public async Task<PlanResponse> MoveMealAsync(Guid planId, Guid mealId, MoveMealRequest request, CancellationToken cancellationToken)
    {
        using var _ = await writeLock.AcquireAsync(cancellationToken);
        var plan = await planValidation.PlanAsync(planId, cancellationToken);
        var meal = PlanValidationEngine.Meal(plan, mealId);
        PlanValidationEngine.CanMove(plan, meal, request.Date);
        if (meal.Date == request.Date)
        {
            return plan.ToResponse([]);
        }

        var from = meal.Date!.Value;
        var swapped = mealPlacement.Move(plan, meal, request.Date);
        await ReconcileAsync(plan, await inputs.SnapshotAsync(cancellationToken), cancellationToken);
        await messages.CommitAsync(cancellationToken);

        var note = swapped is null
            ? $"Moved {meal.Title} to {request.Date.DayOfWeek}."
            : $"Swapped {meal.Title} to {request.Date.DayOfWeek} and {swapped.Title} to {from.DayOfWeek}.";
        return plan.ToResponse([note]);
    }

    public async Task<PlanResponse> SetMealStatusAsync(Guid planId, Guid mealId, MealStatusRequest request, CancellationToken cancellationToken)
    {
        using var _ = await writeLock.AcquireAsync(cancellationToken);
        var plan = await planValidation.PlanAsync(planId, cancellationToken);
        var meal = PlanValidationEngine.Meal(plan, mealId);
        if (meal.Status == request.Status)
        {
            return plan.ToResponse([]);
        }

        var items = await pantry.ListAsync(cancellationToken);
        if (request.Status == MealStatus.Cooked && meal.Status == MealStatus.Planned)
        {
            var finished = shopping.DeductCooked(items, meal);
            foreach (var item in items)
            {
                if (finished.Contains(item))
                {
                    await pantry.RemoveAsync(item.Id, cancellationToken);
                }
                else
                {
                    await pantry.SaveAsync(item, cancellationToken);
                }
            }

            items.RemoveAll(finished.Contains);
        }

        await AnnounceCookingAsync(plan, meal, request.Status, cancellationToken);
        meal.Status = request.Status;
        var stock = items.ToPantrySnapshot(clock.Today(), (await advancedSettings.GetAdvancedAsync(cancellationToken)).ExpiringSoonDays);
        await ReconcileAsync(plan, stock, cancellationToken);
        await messages.CommitAsync(cancellationToken);
        return plan.ToResponse([]);
    }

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
            plan = mealPlacement.EmptyPlan(request.WeekStart, await inputs.StyleAsync(null, cancellationToken), people, clock.GetUtcNow());
            notes.Add($"Started a plan for the week of {request.WeekStart:MMMM d}.");
        }

        PlannedMeal meal;
        if (request.Replaces is Guid replaces)
        {
            meal = PlanValidationEngine.MealToReplace(plan, replaces, request);
            mealPlacement.UseRecipe(meal, recipe, plan.People);
            mealPlacement.ChoosePortions(meal, request.Servings);
        }
        else
        {
            meal = mealPlacement.AddRecipe(plan, recipe, request.Date, request.Slot, request.Servings);
        }

        await plans.SaveAsync(plan, cancellationToken);
        await messages.CommitAsync(cancellationToken, new MealAdded(plan.Id, meal.Id));
        return plan.ToResponse(notes);
    }

    public async Task<bool> CatchUpAsync(Guid planId, CancellationToken cancellationToken)
    {
        using var _ = await writeLock.AcquireAsync(cancellationToken);
        var plan = await plans.FindAsync(planId, cancellationToken);
        if (plan is null)
        {
            return false;
        }

        await ReconcileAsync(plan, await inputs.SnapshotAsync(cancellationToken), cancellationToken);
        await messages.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<PlanResponse> PurchaseAsync(Guid planId, Guid itemId, PurchaseDetails details, CancellationToken cancellationToken)
    {
        using var _ = await writeLock.AcquireAsync(cancellationToken);
        var plan = await planValidation.PlanAsync(planId, cancellationToken);
        ShoppingValidationEngine.CanShopFor(plan);
        var item = ShoppingValidationEngine.ShoppingItem(plan, itemId);
        ShoppingValidationEngine.NotYetPurchased(item);

        await purchases.StockAsync(item, details, cancellationToken);
        await plans.SaveAsync(plan, cancellationToken);
        await messages.CommitAsync(cancellationToken, new ShoppingItemBought(plan.Id, item.Id), new PlanChanged(plan.Id));
        return plan.ToResponse([]);
    }

    public async Task<PlanResponse> PurchaseAllAsync(Guid planId, PurchaseAllRequest request, CancellationToken cancellationToken)
    {
        using var _ = await writeLock.AcquireAsync(cancellationToken);
        var plan = await planValidation.PlanAsync(planId, cancellationToken);
        ShoppingValidationEngine.CanShopFor(plan);
        var toBuy = plan.ShoppingItems.Where(item => !item.IsPurchased && request.Includes(item.Store)).ToList();
        foreach (var item in toBuy)
        {
            await purchases.StockAsync(item, new PurchaseDetails(request.PurchasedOn), cancellationToken);
        }

        var boughtByHand = await purchases.StockManualItemsAsync(request, cancellationToken);
        if (purchases.Haul(plan.Id, toBuy.Count + boughtByHand, request) is { } haul)
        {
            await messages.PublishAsync(haul);
        }

        await plans.SaveAsync(plan, cancellationToken);
        await messages.CommitAsync(cancellationToken, new PlanChanged(plan.Id));
        if (boughtByHand > 0)
        {
            await ReconcileAfterBuyingAsync(plan, cancellationToken);
        }

        return plan.ToResponse([]);
    }

    public async Task<PlanResponse> SetShoppingStoreAsync(Guid planId, Guid itemId, ShoppingStoreRequest request, CancellationToken cancellationToken)
    {
        using var _ = await writeLock.AcquireAsync(cancellationToken);
        var plan = await planValidation.PlanAsync(planId, cancellationToken);
        var item = ShoppingValidationEngine.ShoppingItem(plan, itemId);
        ShoppingValidationEngine.NotYetPurchased(item);
        var stores = await shoppingSettings.ListStoresAsync(cancellationToken);
        ShoppingEngine.SendTo(stores, item, ShoppingValidationEngine.StoreNamed(stores, request.Store));

        await shoppingSettings.SaveStoresAsync(stores, cancellationToken);
        await ReconcileAsync(plan, await inputs.SnapshotAsync(cancellationToken), cancellationToken, stores);
        await messages.CommitAsync(cancellationToken, new GroceryStoresChanged()); // the other open plans follow in the background
        return plan.ToResponse([]);
    }

    private async Task<PlanResponse> StageAsync(
        DateOnly weekStart, bool replace, bool favorPantry, string trigger, PlanStyle style, IReadOnlyList<Guid> keep,
        CancellationToken cancellationToken)
    {
        using var _ = await writeLock.AcquireAsync(cancellationToken);
        var existing = await planValidation.WeekToStageAsync(weekStart, replace, cancellationToken);
        var stock = await inputs.SnapshotAsync(cancellationToken);
        var kept = existing?.Meals.Where(meal => keep.Contains(meal.Id) && !meal.IsLeftover).ToList() ?? [];

        var draft = planning.Plan(await inputs.DraftRequestAsync(weekStart, stock, existing is not null, favorPantry, style, kept, cancellationToken));

        if (existing is not null)
        {
            // Saved separately so the old and new plan never compete for the same week.
            await plans.RemoveAsync(existing.Id, cancellationToken);
            await messages.CommitAsync(cancellationToken);
        }

        await ReconcileAsync(draft.Plan, stock, cancellationToken);
        await messages.CommitAsync(cancellationToken, new PlanStaged(draft.Plan.Id, trigger));

        return draft.Plan.ToResponse(draft.Warnings);
    }

    /// <summary>
    /// Brings a plan back in line after any change: leftover lunches follow the dinners, and the shopping list
    /// follows the meals, the pantry and the stores. Then saves it (the caller commits).
    /// </summary>
    /// <param name="plan">The plan to bring in line.</param>
    /// <param name="stock">The pantry.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <param name="stores">The stores to shop at. Read from the settings when not given.</param>
    /// <param name="maxLeftoverDays">How long leftovers keep. Read from the settings when not given.</param>
    private async Task ReconcileAsync(
        MealPlan plan, PantrySnapshot stock, CancellationToken cancellationToken, IReadOnlyList<GroceryStore>? stores = null, int? maxLeftoverDays = null)
    {
        stores ??= await shoppingSettings.ListStoresAsync(cancellationToken);
        mealPlacement.PlaceLeftovers(plan, maxLeftoverDays ?? (await plannerSettings.GetPlannerAsync(cancellationToken)).MaxLeftoverDays);
        var list = shopping.BuildList(plan, stock, stores);
        shopping.ApplyList(plan, list);
        await plans.SaveAsync(plan, cancellationToken);
        await messages.PublishAsync(new PlanChanged(plan.Id));
    }

    /// <summary>
    /// Announces that a meal was cooked, or that "cooked" was taken back; the food history follows. Called before its
    /// status changes. A meal marked cooked after its day counts as cooked on that day. The event remembers who had
    /// the recipe as a favourite then, so changing favourites later doesn't change the history.
    /// </summary>
    private async Task AnnounceCookingAsync(MealPlan plan, PlannedMeal meal, MealStatus status, CancellationToken cancellationToken)
    {
        if (status == MealStatus.Cooked)
        {
            var today = clock.Today();
            var late = meal.Date is { } day && day < today;
            List<string> favouredBy = [];
            if (meal.RecipeId is Guid recipeId)
            {
                var fans = await favourites.ListForRecipesAsync([recipeId], cancellationToken);
                favouredBy = fans.Select(favourite => favourite.UserName).ToList();
            }

            await messages.PublishAsync(new MealCooked(
                plan.Id, meal.Id, meal.RecipeId, meal.Slot, meal.Title, meal.IsLeftover,
                late ? meal.Date!.Value : today, late ? null : clock.GetUtcNow(), favouredBy));
        }
        else if (meal.Status == MealStatus.Cooked)
        {
            await messages.PublishAsync(new MealUncooked(plan.Id, meal.Id));
        }
    }

    /// <summary>
    /// Reconciles every plan whose week hasn't ended with these stores, and <paramref name="changed"/> too when it is
    /// given, whatever its week. Weeks still being reviewed follow the number of people plans are for first; confirmed
    /// weeks are being shopped for as they are.
    /// </summary>
    private async Task ReconcileOpenPlansAsync(
        IReadOnlyList<GroceryStore> stores, MealPlan? changed, CancellationToken cancellationToken)
    {
        var stock = await inputs.SnapshotAsync(cancellationToken);
        var planner = await plannerSettings.GetPlannerAsync(cancellationToken);
        var maxLeftoverDays = planner.MaxLeftoverDays;
        foreach (var plan in await plans.ListOpenAsync(clock.Today(), cancellationToken))
        {
            if (plan.Status == PlanStatus.Staged && plan.People != planner.People)
            {
                mealPlacement.Resize(plan, planner.People);
            }

            if (plan.Id != changed?.Id)
            {
                await ReconcileAsync(plan, stock, cancellationToken, stores, maxLeftoverDays);
            }
        }

        if (changed is not null)
        {
            await ReconcileAsync(changed, stock, cancellationToken, stores, maxLeftoverDays);
        }
    }

    /// <summary>
    /// After hand-added items were bought and committed, brings the plan being shown in line with the pantry they went
    /// into; the other open plans follow in the background (<see cref="PantryChanged"/>). A second commit, because the
    /// pantry is read from the database: what was bought counts once it is saved.
    /// </summary>
    private async Task ReconcileAfterBuyingAsync(MealPlan? changed, CancellationToken cancellationToken)
    {
        if (changed is not null)
        {
            await ReconcileAsync(changed, await inputs.SnapshotAsync(cancellationToken), cancellationToken);
        }

        await messages.CommitAsync(cancellationToken, new PantryChanged());
    }
}
