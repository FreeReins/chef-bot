# Session 7: Planning project

Goal: `ChefBot.Planning` holds `PlanManager`, the new `ShoppingManager` and `PantryManager`, with no partials.
After this, `ChefBot.Core` holds only registration. MAP.md §6 row 4.

## Steps

1. Add `IShoppingManager` to Contracts. Move manual items, shopping targets, stores and to-do app sending off
   `IPlanManager` (MAP §6). The plan-list `PurchaseAsync`/`PurchaseAllAsync`/`SetShoppingStoreAsync` **stay**
   in PlanManager.
2. Create `src/ChefBot.Planning`. Move `Core/Planning/**`, `PantryManager`, `PlanWriteLock` users and
   `PlannerOptions` wiring.
3. Write `ShoppingManager` from `PlanManager.{ManualItems,ToDoApps}.cs` + the store half of
   `PlanManager.StoresAndStyles.cs`. Its dependencies are in MAP §6. Saving stores still publishes
   `GroceryStoresChanged`.
4. Fold the rest of `PlanManager.*.cs` (AddMeal, Calendar, Schedule, Settings, Shopping, the styles half) into
   classes without partials. It will be over 400 lines, so split by responsibility. A good cut is **PlanManager**
   (stage, meals, confirm, refresh, reconcile, plan-list purchases) and **PlanSettingsManager** (planner
   settings, calendar feed/times, plan styles, schedule). Settings changes already publish
   `PlanningSettingsChanged`. `ReconcileAsync` must stay the single path that rebuilds leftovers and the shopping
   list, so anything that changes a plan stays in PlanManager.
5. `AddPlanning()`. CoreRegistration is now composition only: move anything left in `Core/Managers`,
   `Core/Engines` or the subsystem folders out, and delete the empty folders.
6. Rewire Api: ShoppingEndpoints, StoreEndpoints, ShoppingTools (MCP), CalendarEndpoints, PlanStyleEndpoints and
   any handler that calls a moved method (`grep -rn 'IPlanManager' src/ChefBot.Api`).
7. `TestCore`: `ShoppingManager()` and the others. Fix ManualShoppingTests, ShoppingTargetTests, StoreTests and
   the settings/style tests.
8. Dockerfile COPY. Run `podman build -t chefbot-check .` once, with the default target (not the test target), to
   prove restore and publish work. Ask before running it if podman isn't available.

## Watch out for

- `PlanWriteLock` is a process-wide singleton. Every manager that writes plan or shopping state takes the same
  instance.
- `MealAdded`'s `plans`-queue handler calls `CatchUpAsync`; keep that on PlanManager.

Done when: `scripts/check.sh` is clean, `src/ChefBot.Core` has only `CoreRegistration.cs` (+ any Wolverine policy
classes) and the csproj, and there's no `partial` in ChefBot.Planning.
