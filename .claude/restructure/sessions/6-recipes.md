# Session 6: Recipes project

Goal: `ChefBot.Recipes` holds `RecipeManager` and the new `JournalManager`, with no partials. MAP.md §6 row 3.

## Steps

1. Add `IJournalManager` to Contracts. Move favourites, achievements, history and reviews off `IRecipeManager`
   (MAP §6).
2. Create `src/ChefBot.Recipes`. Move `Core/Recipes/**` (engines, `Transformation/`, `Sites/`, validation,
   mapping).
3. Write `JournalManager` from `RecipeManager.{Favourites,Achievements,History,Reviews}.cs` plus whatever they share
   in `RecipeManager.cs`. Its dependencies are listed in MAP §6.
4. Fold the remaining `RecipeManager.*.cs` (Cookbooks, Health, IngredientNames, Photos, Suggestions) into classes
   without partials. `RecipeManager` will be far over 400 lines, so split by responsibility. A good cut is
   **RecipeManager** (library: CRUD, search, filters, health, images, cookbooks, samples, ingredient names) and
   **RecipeImportManager** (file/archive/web/photo import, AI detail suggestions + sweep). If you add a manager, add
   its interface to Contracts and record it in STATUS. Helpers both use (`AddNewAsync`, `ResponseAsync`, `WordsAsync`)
   move into an engine or a mapping class, never shared by inheritance.
5. `AddRecipes()`; Core references the project with `PrivateAssets="all"`.
6. Rewire Api: RecipeEndpoints (favourite routes), AchievementEndpoints, ReviewEndpoints, HistoryEndpoints,
   AchievementProgressHandler, HistoryProjectionHandler, and any other handler or MCP tool that calls a moved method
   (`grep -rn 'IRecipeManager' src/ChefBot.Api`). An endpoint class whose routes now span two managers injects
   each one per method; every method still calls one manager.
7. `TestCore`: `JournalManager()` (and any new manager). Fix the tests listed in MAP §6.
8. Dockerfile COPY, the reference table in ArchitectureTests. `docs/developers/adding-a-recipe-site.md` paths are
   left for session 8.

## Watch out for

- `RecipeManager` publishes `RecipesAdded`/`RecipeChanged`; `JournalManager` reacts to `MealCooked` through
  HistoryProjectionHandler. Managers in the same subsystem still never call each other: use the existing events.
- Recipe import uses `IAiSettingsAccess` and `AiModels.AiModelFor` from ChefBot.Engines.

Done when: `scripts/check.sh` is clean and there's no `partial` in ChefBot.Recipes.
