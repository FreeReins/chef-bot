# Planning

Owns plans (staging, confirming, meals, leftovers), each plan's shopping list, hand-added shopping, stores, to-do
apps, the pantry, plan styles, planner settings, the weekly schedule and the calendar feed.

Managers: `PlanManager` (every change to a plan), `PlanViewManager` (reads), `PlanSettingsManager`, `ShoppingManager`,
`PantryManager`. `Managers/Purchases` and `Managers/PlanInputs` are helpers the managers share; they never commit.

- Only `PlanManager` changes plans. Each change ends with `ReconcileAsync`, so leftovers and the shopping list stay
  in step, or publishes an event whose `plans`-queue handler calls `CatchUpAsync` (`MealAdded`).
- Plan writes hold `PlanWriteLock`, so two refreshes of one plan can't overlap.
- Ingredient needs come only from `MealRequirements` (`ChefBot.Engines`).
- `PlanSettingsManager` never changes a plan: it publishes `PlanningSettingsChanged` or `ScheduledWeekDue`, which
  `PlanManager` handles.
- Publishes: `PlanStaged`, `PlanConfirmed`, `PlanChanged`, `PlanCleared`, `MealAdded`, `MealCooked`, `MealUncooked`,
  `ShoppingItemBought`, `ShoppingDone`, `ManualShoppingChanged`, `PantryChanged`, `GroceryStoresChanged`.
- Handles (queue `plans`): `MealAdded`, `PantryChanged`, `GroceryStoresChanged`, `PlanningSettingsChanged`,
  `ScheduledWeekDue`, `CheckWeeklySchedule`, and from Recipes `CookbookRemoved`, `IngredientNamesChanged`.

Tests: `tests/ChefBot.Core.Tests/Planning/`, run with `scripts/check.sh Planning`.
