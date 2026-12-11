# Recipes

Owns the recipe library (recipes, photos, cookbooks, exports, health checks), every way recipes come in (files,
archives, web pages, photos, samples, AI suggestions), and the food journal (favourites, reviews, history,
achievements).

Managers: `RecipeManager` (the library), `RecipeImportManager` (imports), `RecipeSuggestionManager` (AI
suggestions), `JournalManager`.

- A recipe site gets its own page reader in `Engines/Transformation/`, registered in `RecipesRegistration`
  (`docs/developers/adding-a-recipe-site.md`).
- AI output is a suggestion people review: nothing an AI model returns is saved without them.
- Downloads go only to public internet addresses.
- Publishes: `RecipesAdded`, `RecipeChanged`, `RecipeArchived`, `CookbooksChanged`, `CookbookRemoved`,
  `IngredientNamesChanged`, `RecipeFavourited`, `RecipeUnfavourited`, `RecipeReviewed`, `RecipeReviewRemoved`,
  `RecipeSuggestionsChanged`, `HistoryRecorded`, `AchievementsUnlocked`, and the jobs `FetchRecipeImages`,
  `SuggestRecipeDetails`.
- Handles: those jobs and `RefreshIngredientNames`; for the journal, Planning's `PlanStaged`, `PlanConfirmed`,
  `MealCooked`, `MealUncooked`, `ShoppingDone` and Accounts' `MemberJoined`, `KitchenOpened`.

Tests: `tests/ChefBot.Core.Tests/Recipes/`, run with `scripts/check.sh Recipes`.
