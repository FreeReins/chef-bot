# Planning

Owns plans (staging, confirming, meals, leftovers), each plan's shopping list, hand-added shopping, stores, to-do
apps, the pantry, plan styles, planner settings, the weekly schedule and the calendar feed.

Managers: `PlanManager` (every change to a plan), `PlanViewManager` (reads, and publishes what a plan needs for a
reminder), `PlanSettingsManager`, `ShoppingManager`, `PantryManager`. `Managers/Purchases` and `Managers/PlanInputs` are helpers the managers share; they never commit.

- Only `PlanManager` changes plans. Each change ends with `ReconcileAsync`, so leftovers and the shopping list stay
  in step, or publishes an event whose `plans`-queue handler calls `CatchUpAsync` (`MealAdded`).
- Plan writes hold `PlanWriteLock`, so two refreshes of one plan can't overlap.
- Ingredient needs come only from `ShoppingEngine.Requirements`. The reminders get them through
  `PlanNeedsWorkedOut`, which `PlanViewManager` publishes for each `SendReminder`.
- Staging a week is `PlanningEngine.Plan`, then `MealPlacementEngine.AddLeftoverLunches`.
- `PlanSettingsManager` never changes a plan: it publishes `PlanningSettingsChanged` or `ScheduledWeekDue`, which
  `PlanManager` handles.
- Publishes: `PlanStaged`, `PlanConfirmed`, `PlanChanged`, `PlanCleared`, `MealAdded`, `MealCooked`, `MealUncooked`,
  `ShoppingItemBought`, `ShoppingDone`, `ManualShoppingChanged`, `PantryChanged`, `GroceryStoresChanged`,
  `PlanNeedsWorkedOut`.
- Handles `SendReminder` (queue `notifications`, publishes `PlanNeedsWorkedOut`), and on queue `plans`: `MealAdded`,
  `PantryChanged`, `GroceryStoresChanged`, `PlanningSettingsChanged`, `ScheduledWeekDue`, `CheckWeeklySchedule`,
  `RefreshOpenPlans` (at startup), and from Recipes `CookbookRemoved`, `IngredientNamesChanged`.

Tests: `src/ChefBot.Core.Tests/Planning/`, run with `scripts/check.sh Planning`.
