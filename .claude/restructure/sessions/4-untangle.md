# Session 4: untangle the shared code in place

Goal: no partial classes left in Core's engines or mapping, every engine and mapper already shaped for its
subsystem, and `ChefBot.Engines` created. Managers stay where they are (they're split in sessions 5–7).
MAP.md §3–5.

## Steps

1. Create `src/ChefBot.Engines` (references ResourceAccess, Contracts, Utilities; Core references it with
   `PrivateAssets="all"`). Move `MealRequirements` + `RequiredIngredient` there. Create `ValidationEngine` (only
   `UserAsync`, `RecipeAsync`) and the static `AiModels` (`AiModelFor`, `AiModelOrNull`). Add `AddEngines()`.
2. Inside `src/ChefBot.Core/`, make subsystem folders: `Planning/`, `Recipes/`, `Accounts/`, `Operations/`, each
   with `Engines/` (and `Engines/Contracts/`) and `Mapping/`. Move engine types per MAP §3 with `mv` + `sed`
   (namespace `ChefBot.Core.<Subsystem>.Engines`). Managers stay in `Managers/` for now.
3. Split `ValidationEngine` per MAP §4 into `AccountValidationEngine`, `OperationsValidationEngine`,
   `PlanValidationEngine`, `ShoppingValidationEngine`, `RecipeValidationEngine` and `JournalValidationEngine`.
   Each takes only the accessors it uses. Update manager constructors to take the ones they call.
4. Split `Mapping` per MAP §5 into `<Subsystem>Mapping` classes. Grep the callers of each mapper first.
5. Split `TransformationEngine`: `IngredientEngine` (Planning), the rest (Recipes) without partials (photo AI →
   `RecipePhotoPrompt`; export → a static `RecipeExport` helper if needed for size); `AiTestQuestion` →
   Operations `AiModelCheck`.
6. Remove the partials in `PlanningEngine` (split by responsibility; name the classes after what they do) and
   merge `NotificationEngine.Achievements` into `NotificationEngine`. Delete `PantryFreshness`.
7. Update `CoreRegistration` and `TestCore` registrations. ArchitectureTests: the "only ValidationEngine reads
   accessors" test now allows any engine named `*ValidationEngine`, and `IsEngine` looks in every
   `.Engines` namespace.
8. Update FileSizeTests' allow-list (`PlanningEngine.cs` should drop off it).

## Watch out for

- No engine may take another engine. Static helpers (`WeekScorer`, `RecipeMatcher`, `AiModels`, ...) are fine.
- Splitting validation changes many manager constructors. Do one subsystem at a time and run `scripts/check.sh`
  after each.
- Keep each method body as it is. This session moves code; it doesn't rewrite it.

Done when: `scripts/check.sh` is clean, and `grep -rn 'partial class' src/ChefBot.Core/{Engines,Planning,Recipes,Accounts,Operations} src/ChefBot.Engines`
finds only source-generator partials.
