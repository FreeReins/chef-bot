# Restructure status

One line per session. `/restructure` does the first unchecked one, top to bottom (phase 0a–0c come before 2). Add notes for the next session under it:
surprises, deviations from MAP.md, or "resume from …" if a session stopped early.

- [x] 0a. Mapper package: new MIT repo `../<Name>`, generator + tests → [sessions/0a-mapper-package.md](sessions/0a-mapper-package.md)
- [x] 0b. Mapper package: pack, CI, coverage, NuGet release, README, funding → [sessions/0b-mapper-release.md](sessions/0b-mapper-release.md)
  - 0a and 0b done by the owner outside these sessions. The package is **Castaway** (`../Castaway`,
    github.com/FreeReins/Castaway). Attributes: `[MapsTo]`, `[MapFrom]`, `[MapIgnore]`, `[MapWith]`,
    `[assembly: MapperDefaults]`. They're `[Conditional]`, so they aren't in the built assembly: find generated
    mappers by `[GeneratedCode("Castaway")]` on the class (`<Entity>Mapping`).
- [x] 0c. Use the mapper in ChefBot (after it's on nuget.org) → [sessions/0c-adopt-mapper.md](sessions/0c-adopt-mapper.md)
  - Castaway **1.0.0** (started on 0.2.0; 1.0.0 has no generator changes).
  - `ResourceAccess/Persistence`: 1,733 → 1,349 lines without migrations (8,829 → 8,445 with). The 18
    `EntityMapping.<Entity>.cs` files (772 lines) are gone. `EntityMapping.cs` (51 lines, `CopyInto`/`SyncChildren`) is a
    plain static class, and also holds `[assembly: MapperDefaults(ToMethod = "ToContract", FromMethod = "ToEntity")]`.
  - `[MapsTo]` (24): AccessLink, AchievementUnlock, AiModel, AiRoute, ApiToken, BackupSettings, CalendarFeed, Cookbook,
    FoodMoment, GroceryStore, InboxEntry, ManualShoppingItem, NotificationSettings, PantryItem, PlanStyle,
    PlannedMealIngredient, RecipeImage, RecipeIngredient, RecipeReview, RecipeSuggestion, ScheduleState,
    ShoppingItem, ShoppingTarget, User. Child rows' foreign keys (`RecipeId`, `MealPlanId`, `PlannedMealId`) and
    settings rows' fixed `Id` are `[MapIgnore]`.
  - `MappingConverters` (partial only for its JSON contexts): JSON columns `ExtraAmounts`, `Rules`, `Changes`, and
    AchievementUnlock's `Key` ↔ `Kind` (`RankKey` moved here from EntityMapping).
  - Hand-written, each its own non-partial class (all listed in `EntityMappingTests.HandWritten`, which fails if an
    entity is neither):
    - `RecipeEntityMapping`: child rows need the recipe's id; reads them in `Position` order. Uses the generated child mappers.
    - `MealPlanEntityMapping` (also covers PlannedMealEntity): meals with the same recipe share one copy; children
      need the plan's/meal's id.
    - `RecipeFavouriteEntityMapping`: the contract's `UserName` comes from another table. Can't be `[MapIgnore]` on the
      contract, because session 3 moves contracts to a project without Castaway's attributes.
    - Security/Planner/Calendar/AdvancedSettings: still inline in `SettingsAccess` (the contract's `IsSaved` isn't
      stored; Advanced also groups its word lists into `ClassifierWords`). No round-trip test: they need a DbContext.
      Session 3's settings split can move them.
    - RecipeImageDataEntity: raw bytes, no contract.
  - Deviation: SettingsAccess's Notification/Backup/Schedule/CalendarFeed bodies now call `ToContract()`/`ToEntity()`.
  - Fixed the now-stale mapping steps in CONTRIBUTING.md, `add-stored-entity` SKILL.md and `docs/developers/data-model.md`.
  - Castaway backlog (owner to file; `gh` isn't installed here): (1) ignore a target-only property from the attributed
    side, e.g. `[MapsTo(typeof(T), Ignore = [..])]`, for contracts in another project (RecipeFavourite, the
    `IsSaved` settings); (2) converters that see the parent, to set a child's foreign key (already on its roadmap);
    (3) flattening (AdvancedSettings, already on its roadmap).
  - Session 3: move the `Castaway` PackageReference, the assembly attribute and `MappingConverters` to
    ChefBot.ResourceAccess. Only one project may use Castaway with shared internals unless the other defines
    `CASTAWAY_NO_ATTRIBUTES`.
  - `../Castaway/README.md` has a new uncommitted "Used by" section naming ChefBot, for the owner to commit.
- [x] 1. Groundwork: this folder, MAP.md, `/restructure` skill, `scripts/check.sh`, `scout` agent (permission allowlist left to the owner)
  - Baseline: 578 tests, 0 warnings, 20,756 lines in ChefBot.Core.
  - Owner approved MAP.md, and decided several managers per subsystem are fine.
  - Decided: our own source-generated mapper as a **standalone NuGet package** (its own MIT repo beside chef-bot,
    README, CI, coverage, Buy Me a Coffee funding), reused by ChefBot now and Invy later. Name chosen in 0a.
- [x] 2. Trim boilerplate: `Rule` guards, commit-with-events → [sessions/2-trim.md](sessions/2-trim.md)
  - Lines in ChefBot.Core (`find src/ChefBot.Core -name '*.cs' -not -path '*/obj/*' | xargs cat | wc -l`):
    **27,426 → 27,235** (without migrations 20,330 → 20,139); `ValidationEngine*.cs` 1,269 → 1,044. 584 → 592 tests.
  - Deviation: `Rule` lives in **`Utilities/Rule.cs`** (`ChefBot.Core.Utilities`), not `Engines/`: DailyTime,
    IngredientCatalog and PlannerOptions throw too, and Utilities may not depend on Engines. Session 3 moves it to
    ChefBot.Utilities, where it must be `public` (subsystems and ResourceAccess use it); session 4 does not move it.
  - `Rule` has `Require`, `Allowed`, `NoConflict`, `OrNotFound`/`OrRuleViolation` (class + struct) as briefed, plus
    `Found(bool, message)` (NotFound from a condition) and `Violation(message)`, a factory for `throw Rule.Violation(…)`
    in `catch` blocks (MaintenanceManager, IngredientCatalog, JsonValues, MealieBackupFormat).
  - `ArchitectureTests.Exceptions_are_thrown_through_Rule` scans `src/ChefBot.Core` only. ChefBot.Api still throws
    its own (SystemEndpoints, CertificateStore, Mcp/RecipeTools): it can't see the internal `Rule`. Session 3 can
    switch them once Rule is public in ChefBot.Utilities, and widen the test to `src/`.
  - Watch for: messages are evaluated before the check, so a message can't read what only exists when the check
    fails (`{taken?.Name}`, `{other?.Title}`, `Archived(Recipe?)` now take null). Relational flips on nullables
    aren't negations (`expiresOn < purchasedOn` became `expiresOn is null || expiresOn >= purchasedOn`).
  - `MessageAccessExtensions.CommitAsync(ct, params events)` replaced 45 publish-then-commit runs. The bare
    `PublishAsync` calls left are conditional (in `if`/`foreach`) or inside helpers that don't commit.
  - FileSizeTests: PlanningEngine cap 425 → 423 (still over 400).
- [x] 3. Foundation projects: Contracts, Utilities, ResourceAccess → [sessions/3-foundation.md](sessions/3-foundation.md)
  - 592 → 594 tests, 0 warnings. `git diff -M` shows 390 renames; ~10 one-line contracts show as add/delete (namespace +
    `public` change more than half the file), as do the split files.
  - Deviation from MAP §1: **ChefBot.Utilities references ChefBot.Contracts** (`Rule` throws the contract exceptions,
    `AiTasks` labels `AiTask`, `IngredientCatalog`/`CatalogEntry`/`DailyTime` use contract messages).
    `ArchitectureTests.AllowedReferences` encodes this.
  - Api needed no code changes: it already used only Contracts + `CoreRegistration`. It references Contracts and Core;
    Core references the three with `PrivateAssets="all"`. The test project references all four directly.
  - `ResourceAccessRegistration.AddResourceAccess(ResourceAccessOptions)` (connection string + the 4 file/folder paths
    Core resolves with `DataPath`/`StoragePath`) and `InitializeDatabaseAsync()` (the PostgreSQL wait + `DatabaseUpgrade`,
    moved from CoreRegistration; `CoreRegistration.InitializeChefBotDatabaseAsync` delegates, so Api is unchanged).
    `UtilitiesRegistration.AddUtilities()` registers TimeProvider, IPasswordHasher, PlanWriteLock; Core still builds
    PlannerOptions and IngredientCatalog from configuration.
  - Backup split: `BackupAccess` (no longer partial), `BackupImporter` (receive/keep/discard), `BackupTables.All` (was
    `BackupAccess.Tables`; `BackupTable<TEntity>` nested in it), `BackupTable`, `BackupRows`, `BackupJson`,
    `BackupOutline` (with nested `PlanOutline`/`Counted`). `CreateFolder`/`PrivateFile`/`Describe` are `internal static`
    on BackupAccess for the importer.
  - Deviation: the Anthropic helper is **`AnthropicModelClient`**, not `AnthropicClient` (that name is the SDK's
    client, which the helper creates). `AiAccess.LogUnreachable` became `internal` for it.
  - Settings: 8 accessors as in MAP §2 plus `SettingsRows` (`FindAsync`/`SaveAsync`). `AiSettingsAccess` is the only one
    with SecretBox/logger. Constructors: PlanManager takes Advanced, Planner, PlanStyle, Shopping; PantryManager
    Advanced; MaintenanceManager Notification, Backup, Ai, Advanced; RecipeManager Ai, Advanced; AccountManager Security.
    Parameter names `<area>Settings`, except `planStyleSettings`.
  - Migrations: the sed also rewrote the entity type-name strings in the released `*.Designer.cs` files; these were put
    back, so released migrations differ only in `namespace`/`using`. `ChefBotDbContextModelSnapshot.cs` keeps the new
    type names (EF rewrites it on every `migrations add`). `.editorconfig`'s generated-code glob points at the new folder.
  - `dotnet ef migrations list --project src/ChefBot.ResourceAccess --no-connect` works without `--startup-project`;
    `--output-dir` is now `Persistence/Migrations`.
  - ArchitectureTests: `In("ResourceAccess"/"Utilities")` read those assemblies; the public-surface test is now
    `Only_the_registration_is_public_in_the_core` plus `Only_the_accessor_contracts_and_the_registration_are_public_in_resource_access`;
    `Project_references_only_point_down` added; the `Rule` scan covers Utilities, ResourceAccess and Core.
    JsonShapeTests/EntityMappingTests now scan the Contracts/ResourceAccess assemblies (they would have passed
    vacuously against Core).
  - Api still throws its own exceptions (SystemEndpoints, CertificateStore, Mcp/RecipeTools): Api doesn't reference
    Utilities, so it can't use `Rule`. Left as is; session 8 can decide.
  - Updated now: AGENTS.md paths/visibility rule, `add-core-operation` and `add-stored-entity` skills (paths,
    `BackupTables.All`, `ResourceAccessRegistration`, `public` contracts), the ef commands in CONTRIBUTING.md and
    MigrationTests. **Left for session 8:** CONTRIBUTING.md "Where things go" table and diagram, and `docs/developers/*`
    (architecture, data-model, request-lifecycle, messaging-and-scheduling, planner), which still say
    `Managers/Contracts/`, `ResourceAccess/...`, `Utilities/`.
  - `using` blocks touched by the sed were re-sorted (System first, then ordinal).
- [x] 4. Untangle shared code in place; ChefBot.Engines → [sessions/4-untangle.md](sessions/4-untangle.md)
  - 594 tests, 0 warnings. ChefBot.Core 10,279 → 10,206 lines (no migrations there now); ChefBot.Engines 145.
  - **ChefBot.Engines** (`src/ChefBot.Engines`, in the slnx; Core references it with `PrivateAssets="all"`, the tests
    directly). Its types are **public** (deviation: the subsystem projects are other assemblies and these are classes,
    not interfaces): `ValidationEngine` (`UserAsync`, `RecipeAsync`, and static **`TimeOfDay`**: Plan and Operations
    both use it, so deviation from MAP §4), static `AiModels`, `MealRequirements`, `Contracts/Messages/RequiredIngredient`,
    and **`PantryFreshness`** (MAP said delete; it holds extension methods `IsExpired`/`DaysLeft`/`FreshnessOn` used by
    ShoppingMapping, PantrySnapshot and NotificationEngine). `EnginesRegistration.AddEngines()` registers ValidationEngine.
  - Core folders: `Planning/`, `Recipes/`, `Accounts/`, `Operations/`, each `Engines/` (+ flat `Engines/Contracts/`, no
    Messages/Services split) and `Mapping/`. Namespaces `ChefBot.Core.<Subsystem>.Engines[.Contracts|.Transformation]`,
    `ChefBot.Core.<Subsystem>.Mapping`. `ChefBot.Core.Engines` and `Managers/Mapping*.cs` are gone. `ParsedIngredient`
    (not in MAP) went to Recipes/Engines/Contracts.
  - Validation: `AccountValidationEngine(accounts)`, `OperationsValidationEngine(backups)`,
    `PlanValidationEngine(plans, cookbooks)`, `ShoppingValidationEngine(pantry, shoppingList)`,
    `RecipeValidationEngine(recipes, cookbooks)`, and **static** `JournalValidationEngine` (no accessors, not registered).
    Members as MAP §4, plus `Review` and `CookbookDraftAsync` (not in MAP) → Journal / Recipe. Manager parameters:
    `validation` (shared), `accountValidation`, `operationsValidation`, `planValidation`, `shoppingValidation`,
    `recipeValidation`. PlanManager takes shared + plan + shopping; RecipeManager shared + recipe; AccountManager shared +
    account; MaintenanceManager operations only; PantryManager shopping only. Only body change: PlanValidationEngine's
    `Planning`/`CalendarTimes` call `ValidationEngine.TimeOfDay(...)`.
  - Mapping: `AccountMapping`, `OperationsMapping`, `PlanMapping`, `ShoppingMapping`, `RecipeMapping`, `JournalMapping`
    (has `ToRating`). Each manager file imports only its own subsystem's mapping namespace, so session 5–7 splits
    should need no mapper moves to ChefBot.Engines/Mapping (none was needed now). AccountManager.Inbox uses no mapper.
    Watch for: IDE0005/`dotnet format` will *not* drop an unused mapping `using`, since every mapper has a
    `ToResponse` overload. Check by removing it and building.
  - Transformation: `IngredientEngine(catalog)` in Planning/Engines (`ToPantryItem` ×2, `ToMealIngredients`; manager
    parameter `ingredientEngine`, since PlanManager has `ingredients` locals; `TestData.Ingredients`). `RecipePhotoPrompt`
    now has `RecipePhotoQuestion`/`ReadPhotoAnswer`. Operations `AiModelCheck.AiTestQuestion()`. `TransformationEngine`
    is 332 lines without partials, so no `RecipeExport` split was needed.
  - PlanningEngine (396 lines, instance: choosing the week) + static **`MealPlacement`** (Meals partial + `Move`, and
    `ForRecipe` now public, used by both) + static **`WeeklySchedule`** (Schedule partial). Off the FileSizeTests list.
    `NotificationEngine` is one file (299 lines).
  - ArchitectureTests: `Engines` assembly in `AllowedReferences`/`Everything()`/the `Rule` scan; `In("Engines")` is
    ChefBot.Engines plus any Core namespace with an `Engines` segment; `IsEngine` likewise;
    `Only_validation_engines_read_through_accessors` (any `*ValidationEngine`, and at least one).
  - AGENTS.md: rule says `*ValidationEngine`s, and ChefBot.Engines is public. **For session 8:** FileSizeTests' failure
    message and CONTRIBUTING.md ("Where things go", `ValidationEngine.Recipes.cs` example) still advise
    `<Type>.<Area>.cs` partials.
  - Helper used for usings: insert then sort (System first, then ordinal), then `dotnet format style ChefBot.slnx
    --diagnostics IDE0005 --severity warn` to prune (~20 s).
- [x] 5. Accounts + Operations projects → [sessions/5-accounts-operations.md](sessions/5-accounts-operations.md)
  - 594 → 595 tests (new `Only_the_registration_is_public_in_the_subsystems`), 0 warnings. ChefBot.Core 10,206 → 8,513
    lines; ChefBot.Accounts + ChefBot.Operations 1,729.
  - **ChefBot.Accounts**: `AccountManager` (ApiTokens folded in, 361 lines), `Engines/` (SecurityEngine,
    AccountValidationEngine, `Contracts/` NewLink, NewApiToken), `Mapping/AccountMapping`, `AccountsRegistration.AddAccounts()`.
    AccountManager keeps `IInboxAccess`: `RemoveUserAsync` still clears the removed person's inbox (same commit).
  - **ChefBot.Operations**: `NotificationManager` (inbox + webhook reminders, 255 lines), `MaintenanceManager` (advanced
    settings, backups, AI models folded in: 241 lines, so **no AiManager**), `Engines/` (NotificationEngine,
    OperationsValidationEngine, AiModelCheck), `Mapping/OperationsMapping`, `OperationsRegistration.AddOperations()`.
    Both registrations also register their engines; those lines left CoreRegistration.
  - Deviation from MAP §6: NotificationManager takes `IAdvancedSettingsAccess` (daily reminders use `ExpiringSoonDays`)
    and **not** OperationsValidationEngine (it only calls its static `InboxNote`/`Webhook`). MaintenanceManager still
    takes NotificationEngine for `BackupName`/`ExpiredBackups` (same subsystem, so fine; session 8 could move those
    two into a backup engine if wanted).
  - Neither csproj has package references; Core references both with `PrivateAssets="all"`, the test project directly.
    Both are in the slnx and the Dockerfile. `INotificationManager` added to Api's `AlwaysUseServiceLocationFor` list.
  - Queues unchanged: `SendDueRemindersHandler` is still on `MessageQueues.Maintenance` though it now calls
    INotificationManager (moving it would change routing; session 8 may decide).
  - ArchitectureTests: `Subsystems` array (add Recipes/Planning there in sessions 6–7: one line each);
    `AllowedReferences` gives every subsystem `BelowSubsystems` and Core the subsystems too. `Layered()` = Core +
    subsystems; `In("Managers")` = any `.Managers` namespace in those, `In("Engines")` = ChefBot.Engines + their
    `.Engines` folders; the `Rule` scan and `Only_managers_commit_and_publish_messages` cover the subsystems.
    `In()` now throws for an unknown area (only those four are used).
  - Tests: `TestCore.NotificationManager()`; InboxTests use it (account setup via `core.AccountManager()`);
    notification calls in NotificationDeliveryTests/ScheduledJobTests moved to it. ReminderAndBackupTests needed nothing.
  - Docs: fixed the handler table in `docs/developers/messaging-and-scheduling.md`. **For session 8:** the manager
    lists in `docs/developers/architecture.md` (l. 40) and CONTRIBUTING.md (l. 75) don't name NotificationManager.
- [x] 6. Recipes project → [sessions/6-recipes.md](sessions/6-recipes.md)
  - 595 tests, 0 warnings. ChefBot.Core 8,513 → 3,807 lines; ChefBot.Recipes 4,729.
  - **ChefBot.Recipes** (in the slnx, Dockerfile; Core references it with `PrivateAssets="all"`, the tests directly):
    `Managers/`, `Engines/` (+ `Contracts/`, `Transformation/`), `Mapping/`, `RecipesRegistration.AddRecipes()`, which
    now also registers the file formats, page readers, TransformationEngine, History/AchievementEngine and
    RecipeValidationEngine (those lines left CoreRegistration). The `AngleSharp` PackageReference moved from Core to here.
  - Three managers, no partials (only `[GeneratedRegex]` ones remain, as README allows):
    - **RecipeManager** (321 lines): list/search/filters/get, export, CRUD, archive, images, cookbooks, health,
      `RefreshIngredientNamesAsync`.
    - **RecipeImportManager** (355, new; `IRecipeImportManager` in Contracts): `FetchImagesAsync`, file formats,
      file/archive/web/photo import, **samples** (deviation from the brief's cut: `AddSamplesAsync` shares
      `AddNewAsync` with the imports, which commits, so samples went here rather than sharing it), AI suggestions + sweep.
    - **JournalManager** (286; `IJournalManager`): favourites, achievements, history (record + get), reviews.
      Dependencies as MAP §6, minus JournalValidationEngine (static, so not injected).
  - Shared helpers: **`Mapping/RecipeViews`** (static extension methods taking the accessor the manager passes in:
    `FavouredByAsync`, `RatedAsync`, `SuggestedAsync`, `CookbookNamesAsync`, and `Recipe.ResponseAsync(favourites,
    reviews, suggestions, cookbooks, ct)`). Each manager keeps one-line private `ResponseAsync`/`ActiveAsync` wrappers;
    `ActiveAsync` uses the new static **`RecipeValidationEngine.Active(Recipe)`**. `CreateAsync` builds its
    `RecipesAdded` inline (the `Added` helper stayed in the import manager).
  - Api: journal endpoints/handlers inject `IJournalManager journal`; suggestion endpoints and the
    FetchRecipeImages/SuggestRecipeDetails handlers `IRecipeImportManager imports`; RecipeEndpoints per method. Both new
    interfaces are in `ResolveChefBotServicesFromContainer`. Crefs in `FetchRecipeImages`/`SuggestRecipeDetails` updated.
  - **Open for the owner:** MCP `RecipeTools` now takes both `IRecipeManager` and `IRecipeImportManager`;
    `import_recipe_from_url` resolves the cookbook name with `recipes.ListCookbooksAsync` and then calls
    `imports.ImportFromWebAsync`, so that one tool calls two managers (before, it called one manager twice).
  - Tests: `TestCore.RecipeImportManager()`/`JournalManager()`; `HandleEventsAsync` records history through
    JournalManager. Tests whose `recipes` variable only called moved methods now name it `journal`/`imports`; mixed
    ones call `core.JournalManager()`/`core.RecipeImportManager()` inline. `ArchitectureTests.Subsystems` has Recipes.
  - **For session 8:** `docs/developers/adding-a-recipe-site.md` paths (the CoreRegistration step is now
    `RecipesRegistration`), manager lists in `docs/developers/architecture.md` and CONTRIBUTING.md (RecipeImportManager,
    JournalManager), FileSizeTests still caps `RecipePdfWriter.cs` at 426.
- [x] 7. Planning project → [sessions/7-planning.md](sessions/7-planning.md)
  - 595 tests, 0 warnings (also with `--no-incremental`: `scripts/check.sh` builds incrementally and can miss warnings
    in a project that didn't recompile). ChefBot.Core 3,807 → 151 lines (CoreRegistration only); ChefBot.Planning 3,726.
  - **ChefBot.Planning** (slnx, Dockerfile; Core references it with `PrivateAssets="all"`, the tests directly):
    `PlanningRegistration.AddPlanning(PlannerOptions)` registers the options (Core still reads them from configuration),
    the planning engines and the managers. `ArchitectureTests.Subsystems` has Planning.
  - **Five managers, no partials**, decided with the owner (the brief's cut didn't fit: saving planner settings and
    the weekly schedule change plans, and PlanManager was still 550 lines without them):
    - **PlanManager** (390): stage, regenerate, clear, confirm, refresh, catch-up, meal edits, plan-list purchases,
      and new **`StageScheduledWeekAsync(weekStart)`**. Still the only class that changes plans; `ReconcileAsync` is
      still the single path.
    - **PlanViewManager** (new, `IPlanViewManager`): `GetCurrent`, `Get`, `ListOpen`, `GetIngredients`, `GetAlternatives`.
    - **PlanSettingsManager** (new, `IPlanSettingsManager`): calendar feed and times, plan styles, `ForgetCookbook`,
      planner settings, `CheckWeeklySchedule`, `NextScheduledStaging`.
    - **ShoppingManager** (new, `IShoppingManager`): manual items, shopping targets/to-do apps, stores (MAP §6).
    - PantryManager unchanged.
  - **Behaviour change (owner's choice, "settings via events"):** `SavePlannerSettingsAsync` no longer resizes staged
    weeks itself. When people or leftover days change it publishes the existing `PlanningSettingsChanged`, and
    `RefreshOpenPlansAsync` now resizes staged weeks whose `People` differs from the setting before reconciling.
    The weekly check records `LastStagedWeek` and publishes the **new `ScheduledWeekDue(WeekStart)`**
    (`chefbot.scheduled-week-due.v1`, in ContractJsonContext) in one commit. The new `ScheduledWeekDueHandler`
    (plans queue) calls `IPlanManager.StageScheduledWeekAsync` and logs `ChefBotException`s, as CheckWeeklyScheduleHandler did
    before (that handler is now a one-liner). Changing leftover days now also reaches confirmed weeks' leftovers through
    the refresh (before, they only caught up at the next refresh, e.g. after a pantry change). Tests call
    `HandleEventsAsync()` after these; TestCore handles `ScheduledWeekDue`.
  - **Two helper classes in `Planning/Managers/`** (not managers or engines, so the architecture tests don't classify
    them. Session 8 decide whether to keep the pattern or add a test for it):
    - `Purchases` (PlanManager + ShoppingManager): stocks the pantry from a plan item or a hand-added item,
      `StockManualItemsAsync`, `AtStore`, and `Haul(...)` returns the `ShoppingDone` event (or null). It never publishes
      or commits; the managers do.
    - `PlanInputs` (PlanManager + PlanViewManager), read-only: `SnapshotAsync`, `StyleAsync`/`StyleNamedAsync`,
      `DraftRequestAsync` (builds the PlanRequest that StageAsync used to build inline).
  - Api: CalendarEndpoints, CookbookRemovedHandler, CheckWeeklyScheduleHandler, the planning and style routes in
    PlanStyleEndpoints and the startup "next staging" log use `IPlanSettingsManager`; Shopping/StoreEndpoints use
    `IShoppingManager`; the PlanEndpoints reads use `IPlanViewManager`. MCP `ShoppingTools(IPlanViewManager, IShoppingManager)`,
    `PlanTools(IPlanManager, IPlanViewManager)`: each tool still calls one manager. All three new interfaces are in
    `ResolveChefBotServicesFromContainer`.
  - Docs: `messaging-and-scheduling.md` handler table, `reference/api.md` (`PUT /api/planning` resizes in the background).
    **For session 8:** manager lists in `architecture.md`/CONTRIBUTING.md (PlanViewManager, PlanSettingsManager,
    ShoppingManager); `docs/admin/settings.md` and `using/plan-styles.md` still say staged weeks are resized, which is
    true but now happens a moment later.
  - Tests: TestCore has `PlanViewManager()`, `PlanSettingsManager()`, `ShoppingManager()`. Calls were rewritten per test
    method: the variables are `views`, `planSettings`, `shopping`, and `var core = …` was added where a test built
    its TestCore inline.
  - `podman build -t chefbot-check .` (default target) succeeded: restore, codegen and publish work with ChefBot.Planning.
- [ ] 8. Finish: tests, docs, AGENTS.md, skills, evals, review of calls to more than one manager, clean up → [sessions/8-finish.md](sessions/8-finish.md)
