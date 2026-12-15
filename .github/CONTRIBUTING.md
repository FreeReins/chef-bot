# Contributing to ChefBot

Thanks for helping. This page covers how the code is organized and what a change needs. The
[developer guide](../docs/developers/index.md) explains the design behind it: the layers, messaging, the planner, the
data model and security.

## Build and test

Everything runs in containers, so only Podman is required (`docker build` works the same for the image):

```sh
podman build --target test .      # restore, build and run the tests
deploy/podman/install.sh --build  # build the image and run it as a Quadlet service
deploy/podman/uninstall.sh        # stop and remove it again, keeping the data (--delete-data removes it)
```

ChefBot ships as one container, running its own PostgreSQL ([the bundled database](../docs/developers/building-and-releasing.md#the-bundled-database)),
and as a Windows installer and portable exe built by `deploy/windows/build.ps1`. A new setting that people should
be able to change goes in `chefbot.env.example` and the [settings reference](../docs/admin/settings.md); a new port
goes in the unit `install.sh` writes, `deploy/compose/compose.yaml` and `deploy/windows/Package.wxs` (its firewall
rules), with a note in the install guides under `docs/getting-started/`. Anything ChefBot writes goes under
`Data:Root` (`CoreRegistration.StoragePath`), never in a new volume.

To see changes as you make them, with the .NET 10 SDK and Podman installed:

```sh
scripts/dev.sh        # dev database in a container, app on this machine with hot reload
scripts/dev.sh test   # rerun the tests on every save
scripts/dev.sh fresh  # like scripts/dev.sh, but deletes the dev database first, so setup runs again
```

The dev copy uses its own database (`chefbot-dev-db`) and never touches an installed ChefBot. It runs on
<http://localhost:8080> and <https://localhost:8443> with its own self-signed certificate, or on 5080 and 5443
when those ports are taken. The web page also runs on <http://localhost:5173>, where it reloads as you save;
use that address while working on the page. `scripts/dev.sh help` lists the other commands. After changing
an entity, add a migration (see "Database changes"); the dev copy applies it when it next starts.

With the .NET 10 SDK installed you can also work directly:

```sh
dotnet build src/ChefBot.slnx
dotnet run --project src/ChefBot.Core.Tests         # TUnit tests are an executable
(cd src && dotnet test --solution ChefBot.slnx)  # the same tests through dotnet test; it reads src/global.json
```

## Where things go

ChefBot's back end is split into projects by what changes for different reasons. Project references only point
down, so the compiler refuses a call in the wrong direction, and `ArchitectureTests` checks the rest.

```
ChefBot.Api            endpoints, message handlers, MCP tools: each calls one manager
   ▼
ChefBot.Core           composition only: CoreRegistration calls each project's Add…(), Wolverine setup, error policies
   ▼
ChefBot.Planning   ChefBot.Recipes   ChefBot.Accounts   ChefBot.Operations      subsystems: managers + their engines
   ▼                  (a subsystem never references another; managers react to each other through messages)
ChefBot.ResourceAccess accessors, EF Core entities, migrations, backups
   ▼
ChefBot.Contracts, ChefBot.Utilities
```

| Project | Holds | Visibility |
|---|---|---|
| `ChefBot.Contracts` | The manager interfaces (`Services/I*Manager`), their requests and responses, which are the HTTP JSON bodies, the commands and events sent through the message bus (`Messages/`), `ChefBotException` and the exceptions built on it, `ContractJsonContext`, `MessageQueues` | public |
| `ChefBot.Utilities` | `IngredientCatalog`, `Rule` (the guard clauses that throw ChefBot's exceptions), the settings options, password hashing, `PlanWriteLock`, and extension methods for plain values: `TextExtensions`, `UnitExtensions`, `WeekExtensions`, `DailyTimeExtensions`, ... | public |
| `ChefBot.ResourceAccess` | The accessor interfaces (`Contracts/Services/`) and the plain data they take and return (`Contracts/Messages/`); the accessors, EF Core entities, `ChefBotDbContext` and migrations (`Persistence/`), backups (`BackupTables`) | contracts public, the rest internal |
| `ChefBot.Planning` | Plans, shopping, stores, the pantry, plan styles, planner settings, the calendar feed: `PlanManager`, `PlanViewManager`, `PlanSettingsManager`, `ShoppingManager`, `PantryManager` | internal |
| `ChefBot.Recipes` | The recipe library, imports and the food journal: `RecipeManager`, `RecipeImportManager`, `RecipeSuggestionManager`, `JournalManager` | internal |
| `ChefBot.Accounts` | Setup, sign-in, people, security settings, API tokens: `AccountManager` | internal |
| `ChefBot.Operations` | The inbox, reminders, backups, AI models, advanced settings: `NotificationManager`, `MaintenanceManager` | internal |
| `ChefBot.Core` | `CoreRegistration` | internal apart from it |
| `ChefBot.Api` | The clients of the core: Wolverine HTTP endpoints (`Endpoints/`), message handlers and the startup step that schedules the timed jobs (`Messaging/`), the live updates stream (`Live/`), the MCP server's tools (`Mcp/`), sign-in (cookies, and API tokens for `/mcp`), HTTPS (`Https/`, with its own records, since HTTPS belongs to the host rather than the core), the bundled PostgreSQL (`Database/`); serves the web page. References only `ChefBot.Contracts` and `ChefBot.Core` | |
| `ChefBot.Web` | The web page: Svelte 5 components built with Vite into `ChefBot.Web/dist`, which `ChefBot.Api` serves | |

Each project exposes one `public static Add<Project>(this IServiceCollection)` in `<Project>Registration.cs`, and
`src/Directory.Build.props` lets the test project see every project's internals.

Inside a subsystem project:

| Folder | Holds | Rules |
|---|---|---|
| `Managers/` | The manager classes, one per area of use | Orchestrate a use case: load through accessors, hand the data to engines, save, and commit once through `IMessageAccess.CommitAsync`, which also sends what they published. Never call another manager |
| `Engines/` | The engines (verbs: `PlanningEngine`, `TransformationEngine`, `MealPlacementEngine`, ...), the subsystem's `<Area>ValidationEngine`s, and engine internals: classes only engines use (`WeekScorer`, `WeekSelector`, `RecipeMatcher`, `AmountTotals`, ...), which split a large engine's business logic or share it between two engines | Never call a manager or another engine. An engine has no non-private static members: managers inject it. Only the `*ValidationEngine`s read through accessors, for rules that depend on what is stored; the others take everything as arguments and can be tested without a database. Managers and mappers never call an engine internal: what they need is an engine method. Anything else in `Engines/` is a `*Engine`, a record, a `*Extensions` class or a plug-in; `ArchitectureTests` checks all of this from method bodies, so a static call counts as much as an injected one |
| `Engines/Contracts/` | The records engines take and return (`PlanRequest`, `PlanDraft`, ...), and plug-in interfaces such as `IRecipeFileFormat` and `IRecipePageReader` | |
| `Extensions/` | `<Type>Extensions`: logic on data that holds no business rule, such as parsing, lookups and derived values (`PantrySnapshotExtensions`, `CookingStepExtensions`, `RecipeExtensions`) | Used by anything in the subsystem. Extensions every project needs go in `ChefBot.Utilities`, and extensions of a data contract next to it |
| `Mapping/` | `<Subsystem>Mapping`: static extension methods from data contracts to responses (split by aggregate when one grows, as `RecipeMapping` and `JournalMapping`) | |

Placement:

- **A type lives in the lowest project all its users can reference, and no lower.** One subsystem using it means
  it lives in that subsystem. There is no shared engine project: data, and logic on data with no business rule, can
  move down to `ChefBot.ResourceAccess` (next to the data contract) or `ChefBot.Utilities`, but a business rule stays
  in the subsystem that owns it, and another subsystem gets its result through a message (as Planning's
  `PlanNeedsWorkedOut` gives the reminders what a plan still needs). Reading a setting with its fallbacks counts as
  data: `AiSettingsExtensions.ModelFor` (the model chosen for a task, else the default, else the first) lives next to
  `AiSettings`, so Recipes and Operations read it one way.
- **Validation:** each subsystem's checks, including its load-or-throw lookups (a user, a recipe), live in its own
  `<Area>ValidationEngine`. A one-line lookup two subsystems both need is written in each.
- **Mapping between entities and data contracts** is written at build time by
  [Castaway](https://github.com/FreeReins/Castaway): `[MapsTo(typeof(<Contract>))]` on the entity, `[MapIgnore]` on a
  property that isn't copied (`Direction = MapDirection.From` for a navigation property that's read but never
  written), `[MapWith]` for a converter. A child row's parent key is `[MapFromParent(nameof(<Parent>.Id))]`, a list
  read in order is `[MapOrderBy]`, a column filling a nested contract object is `[MapFrom("Words.MainWords")]`, a
  contract value no column holds is `[MapValue]` (as `IsSaved`) or an `Inputs` parameter (as a favourite's
  `UserName`), and `PreserveReferences` keeps shared objects shared (`MealPlanEntity`). Accessors call what it
  generates: `rows.ToContractList()` for a list, `contract.ToEntity(tracked)` to save over a tracked row, and
  `ProjectToContract()` only in an `AsNoTracking()` query (a tracked read must see changes made earlier in the
  request). No entity is mapped by hand.
- **No hand-written `partial`.** A class over 400 lines (`FileSizeTests`) is split by responsibility into a new
  class with its own name, never into `<Type>.<Area>.cs` files. A `partial` is allowed only where a source
  generator needs one (`[LoggerMessage]`, `[GeneratedRegex]`, `[JsonSerializable]`), in one file;
  `NoPartialsTests` checks.

Rules of thumb:

- **A class is either data or a part of the architecture.** Data is a record or plain class with no logic: requests,
  responses, data contracts, engine contracts. The parts are managers, engines, accessors and utilities. Logic about
  data with no business rule in it (parsing, formatting, lookups, values derived from other fields) goes in a static
  `<Type>Extensions` class, using C# 14 extension properties where the logic was a property. A business rule, which
  is a decision about meals, recipes, people or the household, goes in an engine, never in an extension method.
- An endpoint, handler or MCP tool method binds the request, calls one manager method and returns what it gives
  back. When it would need a second manager, the first one gets a method that does both. Admin-only endpoints
  carry `[Authorize(Policy = Sessions.AdminPolicy)]`; nothing checks for admins inside the core.
- Managers that need to react to each other do it with messages: one publishes an event or command through
  `IMessageAccess.PublishAsync`, and a handler in `ChefBot.Api/Messaging/` calls the other. For example,
  `PantryManager` publishes `PantryChanged` and its handler calls `IPlanManager.RefreshOpenPlansAsync`.
- Messages are kept in PostgreSQL (the `wolverine` schema) and only sent once the transaction that published
  them commits. Managers publish events, facts that already happened (`MealCooked`, `RecipesAdded`), and each
  subscriber runs on its own: an event with three handlers (`PlanStaged`: the webhook, the achievements check and
  the live page) is handled three times, each on its handler's queue (`MessageQueues`, set by `[StickyHandler]`).
  Queues that must not overlap run one message at a time (`plans`, `history`, `achievements`, `maintenance`).
- A message can arrive twice, so every handler must be safe to repeat: work things out again from what is saved
  (the achievements check), or check a marker (food moments keep the message they came from). Handlers log
  expected problems, such as a photo that can't be downloaded, rather than throwing. Retries are never written by
  hand: `CoreRegistration` retries database hiccups and unreachable outside services (throw
  `TransientDeliveryException` for those), and sends anything else to the `wolverine_dead_letters` table.
- Messages are stored, so their shapes are a contract: each has `[MessageIdentity("chefbot.<name>.v1")]` and a line
  in `ContractJsonContext`, and only gains fields. A breaking change gets a new `.v2` identity.
- Timed jobs schedule their own next run (`IMessageAccess.ScheduleAsync`) and save when it is due; a scheduled
  message due at another time is stale and does nothing, so only one is ever waiting. `StartupJobs` asks each job
  to look once at startup.
- Some state lives in this one process, which is fine for one ChefBot per database: `PlanWriteLock`,
  `LiveUpdates` (the `/api/live` stream) and `HttpsPolicy`. A second server would need a PostgreSQL advisory
  lock, LISTEN/NOTIFY and a broadcast respectively; don't add more such state without listing it here.
- One way to do each thing. Ingredient needs come only from `ShoppingEngine.Requirements`. Every change to a plan goes
  through `PlanManager`, which ends each change by placing the leftover lunches and rebuilding the shopping list,
  so they can't drift. Plan changes run one at a time (`PlanWriteLock`), which is enough because ChefBot runs as
  a single instance per database. `PlanSettingsManager` and other subsystems never change a plan: they publish an
  event that `PlanManager` handles.
- Recipe file imports are pluggable. To read a new kind of file, implement `IRecipeFileFormat` (from
  `ChefBot.Recipes/Engines/Contracts/`) in `ChefBot.Recipes/Engines/Transformation/` and register it in
  `RecipesRegistration.cs`; `TransformationEngine` picks it by file name ending and the web page's file picker
  lists it automatically.
- Recipe web pages are pluggable the same way. `SchemaOrgPage` reads any site from its schema.org data; a site
  that needs more gets its own `IRecipePageReader` (see [Adding a recipe site](../docs/developers/adding-a-recipe-site.md)). Pages
  and photos are downloaded through clients set up with `OnlyToPublicWeb()` (`PublicWebExtensions`, `ChefBot.ResourceAccess`), which refuses private network
  addresses, so a link can't reach the database or the home network. Keep any new download of an address someone
  else chose on it.
- Something new to store: add the entity in `ChefBot.ResourceAccess/Persistence/`, the data contract in
  `ChefBot.ResourceAccess/Contracts/Messages/`, put `[MapsTo(typeof(<Contract>))]` on the entity, and add a line
  to `BackupTables.All` (in `BackupTables.cs`) so backups include it. `SchemaTests` fails when a table is neither
  backed up nor listed as left out, or an enum column isn't stored by name. Accessors return copies, never tracked
  entities, and never call each other. Backups are the entities serialized as JSON, so renaming an entity property
  changes the backup format: keep old names readable.

## Adding a recipe site

See [Adding a recipe site](../docs/developers/adding-a-recipe-site.md) in the developer guide.

## Tests

Tests use [TUnit](https://tunit.dev), in one project, `src/ChefBot.Core.Tests/`, with a folder per subsystem
(`Planning/`, `Recipes/`, `Accounts/`, `Operations/`), `Shared/` for the architecture, schema and other
cross-cutting checks, `Fakes/` and `Support/` (`TestCore`, `TestData`). New logic needs tests beside the existing
ones for its subsystem; `scripts/check.sh Planning` runs one folder.
Assertions are awaited: `await Assert.That(actual).IsEqualTo(expected);`.

- Engines are tested directly, with the small catalog and recipe library in `TestData.cs`.
- Managers are tested with the in-memory accessors (`FakeRecipes`, `FakePlans`, ..., `NoBackups`), wired up by
  `TestCore` (`new TestCore().PlanManager()`). They hand out copies the way the real ones do, and
  `FakeMessages` records what was published.
- The test project can see every project's internal types (`InternalsVisibleTo`, from `src/Directory.Build.props`).

## Database changes

The schema comes from EF Core migrations in `src/ChefBot.ResourceAccess/Persistence/Migrations/`.
`InitializeChefBotDatabaseAsync` applies them through `DatabaseUpgrade` (from `ChefBotStartup`, registered before
the message bus), so no handler meets an old schema, and the message bus then creates its own tables in the
`wolverine` schema. The first migration, `Baseline`, is the schema as `EnsureCreated` made it before ChefBot used
migrations. A database made that way has no migration recorded in `__EFMigrationsHistory` (the table may be missing or empty), so it is marked as being at `Baseline` and then
gets only the newer migrations.

After changing an entity:

```sh
cd src                         # dotnet-tools.json, which pins dotnet-ef, is here
dotnet tool restore            # once
dotnet ef migrations add <WhatChanged> --project ChefBot.ResourceAccess --output-dir Persistence/Migrations
```

Then change the new migration class from `public` to `internal` (`ArchitectureTests` checks it). Read its `Up`
before committing. `MigrationTests` fails while the model has changes no migration covers. Never edit, rename or
delete a migration that has been released: fix it with a new one. The generated files are left out of the analyzers
(`src/.editorconfig`) and of `FileSizeTests`.

## Code made at build time

ChefBot doesn't use reflection-based JSON or compile code while running. That keeps startup quick and is the
groundwork for Native AOT.

**JSON.** Every JSON body, message and file is read and written through a source-generated `JsonSerializerContext`:

- `ContractJsonContext` (`ChefBot.Contracts/ContractJsonContext.cs`) covers the records in
  `ChefBot.Contracts/Messages/`.
  The API uses it for request and response bodies, and the message bus uses it for the commands and events it stores.
- `ApiJsonContext` (`ChefBot.Api/ApiJsonContext.cs`) covers the bodies defined in the API project.
- `McpJsonContext` (`ChefBot.Api/Mcp/McpJsonContext.cs`) covers the MCP tools' own parameters; their results are
  `ContractJsonContext` records.
- Each accessor that reads a file or talks to another service has its own private context next to its JSON types:
  backups, the webhook, the sample recipes, the known stores and the ingredient catalog.

A new request, response, command or event needs a `[JsonSerializable]` line in its context. Records used inside a
listed one are included automatically. `JsonShapeTests` fails when something in `ChefBot.Contracts/Messages/` is missing.
It also checks that every shape reads JSON the way reflection does. Two things behave differently from reflection:

- When a type has `init` properties, the generator sets all of them, so a field the JSON leaves out loses its
  `= ...` default and becomes null or zero. Prefer positional records. For a list that may be missing, write
  `{ get; init => field = value ?? []; } = [];`, as `CatalogEntry` does.
- The values in `Notification.Data` must be types listed on `NotificationAccess.WebhookJson`.

**Wolverine's generated code.** Wolverine generates the code that calls each endpoint and handler. Debug builds
generate and compile it at startup with Roslyn, so changing an endpoint or handler needs no extra step. Release
builds compile in code written beforehand to `src/ChefBot.Api/Internal/Generated/` and leave Roslyn out. That
folder isn't in git, and the image build writes it from the source. To run a Release build on your own machine:

```sh
rm -rf src/ChefBot.Api/Internal/Generated           # codegen write never deletes files for removed endpoints
dotnet run --project src/ChefBot.Api -- codegen write   # starts the app far enough to write the code; no database needed
dotnet build src/ChefBot.slnx -c Release
```

If a Release build is missing the code for an endpoint or handler, it stops at startup with an error that names
it. Run the commands above again to fix it.

## The web page

`src/ChefBot.Web` is a [Svelte 5](https://svelte.dev) page, written in plain JavaScript and built with Vite.
Node is only needed to build it: `scripts/dev.sh` and the image build use Node from a container when this machine
has none.

- `src/lib/state.svelte.js` holds everything the page shows (`app`), with `run()`, toasts and the confirmation
  dialog. The actions that load or change it are in one module per area: `plan`, `shopping`, `recipes`, `setup`,
  `settings` and `session` (`src/lib/<area>.svelte.js`). `app.svelte.js` re-exports them all, so components
  import from it; the modules in `src/lib/` import from each other directly. Svelte redraws what changed.
- Offline mode: `public/sw.js` is a service worker that keeps the page itself (index.html and `/assets`, never
  `/api`). `src/lib/offline.svelte.js` saves what the Shopping and Pantry tabs show in localStorage and shows it
  when ChefBot can't be reached (`app.offline`). `src/lib/outbox.svelte.js` queues the shopping changes made
  meanwhile and sends them in order once ChefBot answers. `api()` fails with `error.offline` when a request never
  reached ChefBot. An action that should work offline catches that and makes its change through the outbox, as
  the actions in `shopping.svelte.js` do. `tests/offline.spec.js` covers it, using `api.offline` in the stub.
- Every view has its own address (`/recipes/{id}`, `/settings/backups`, ...) so it can be bookmarked. The list
  is at the top of `src/lib/addresses.js`. Move between views with plain `<a href>` links or `go(path)` from
  there, not by setting `app.tab`; the server answers any path that isn't a file or `/api` with `index.html`.
- `src/App.svelte` is the header, tabs and footer. Each screen is a component: `screens/` for setup and
  sign-in, `tabs/` for the tabs, `settings/` for the Settings sections, and `components/` for pieces used in
  more than one place (the sample picker, file import, setup progress bar).
- `src/styles.css` holds the colours and the shared building blocks: buttons, cards, rows, chips, forms and
  lists. Styles only one component uses go in that component's `<style>` block, where Svelte scopes them.
- Each colour in `styles.css` is a token written as `light-dark(light, dark)`, so it is defined once for both
  themes. The page follows the device until someone picks a theme with the sun and moon button
  (`lib/theme.svelte.js`), which sets `data-theme` on `<html>`. Use the tokens rather than new hex values:
  `--good`/`--warn`/`--bad`/`--info` with their `-bg` tints for status, `--accent-2` for small warm highlights,
  and `--area-<tab>` for a tab's own colour on icons and borders, never on body text.
- Settings save by themselves rather than with a Save button: `autosave()` from `lib/autosave.svelte.js` debounces
  the save, checks it can be sent, and saves anything waiting when the section closes; `components/SaveStatus.svelte`
  says how it went. Forms that send something once, such as signing in or adding an item, keep their button and
  wrap the work in `pending(event, ...)` from `lib/pending.js`, so a second click doesn't send it again.
- `scripts/dev.sh web` builds the page once into `src/ChefBot.Web/dist`, which is build output and not in git.
  Use it before a plain `dotnet run`, and to check that the page still builds. Run from the source tree, the API
  serves the page from that folder; the image copies it into the app's `wwwroot` (`WebPage.cs` in `ChefBot.Api`).
  The page's files are compressed with Brotli or gzip; API answers aren't.

### Accessibility tests

`scripts/dev.sh web-test` checks every screen of the page with [axe](https://github.com/dequelabs/axe-core) (WCAG 2.2
A and AA, plus axe's best practices) in real Chromium, in light mode, dark mode and at phone width, and tests
the keyboard behaviour axe can't see. It takes about a minute and a half, prints a dot per test, and exits.
Arguments go to `playwright test`: `scripts/dev.sh web-test --project desktop-dark -g schedule`, or `--reporter=list` to
see each test's name.

`scripts/dev.sh web-shot /history` screenshots one address of the page, answered from the same stubs, in each project
into `src/ChefBot.Web/shots/` (`tests/screenshot.spec.js`, which normal runs skip).

- The tests are in `src/ChefBot.Web/tests/`: `a11y.spec.js` has one row per screen or state in `VIEWS`, and
  `keyboard.spec.js` checks focus and keys. To cover a new screen, add a row to `VIEWS`.
- No ChefBot or database runs. `fixtures.js` answers every `/api` request from `data.js`, one realistic
  household whose shapes match the C# response records. Use `api.set({ 'POST /api/invites': ... })` in a
  test to change an answer, and `reply(status, body)` for a failure. A request with no answer fails the test,
  so when the page starts calling a new endpoint, add a default answer for it.
- Colour contrast is checked, so fade things with the muted colours, not `opacity`: text under `opacity` loses
  contrast. Don't turn axe rules off. If one is genuinely wrong for an element, pass `disable` at that one call
  and say why.
- The tests always run in Playwright's container, whose version must match the exact `@playwright/test`
  version pinned in `package.json`. Bump both together. The container is Ubuntu, and `node_modules` in the
  source folder may come from the Alpine Node container, so the tests keep their own copy in the
  `chefbot-web-test-modules` volume. `podman volume rm chefbot-web-test-modules` starts it afresh.
- The tests open a production build of the page (built into `node_modules/.cache/playwright-web` and served by
  `vite preview`), not Vite's dev server, so each page load is a few files. The service worker is blocked, so the
  stubs answer every request.
- In CI (`.github/workflows/ci.yml`), `dorny/paths-filter` picks the checks a pull request needs: the web tests
  (split across three runners) only when `src/ChefBot.Web/` or `ci.yml` changes, and the image build unless the only
  changes are Markdown outside `docs/`, workflows or agent files. A skipped check counts as passed for `checks`.

## Releases

Every merge to `main` can release. Pull requests are squash merged, and the title becomes the commit message, so a
title must be a [Conventional Commit](https://www.conventionalcommits.org); the **PR title** check says how when one
isn't. The release workflow reads the messages since the last tag and picks the version:

| Title starts with | Release |
|---|---|
| `fix:`, `perf:` (`fix(web): ...` with a scope) | patch, 1.4.2 → 1.4.3 |
| `feat:` | minor, 1.4.2 → 1.5.0 |
| `feat!:` or any type with `!`, or a `BREAKING CHANGE:` line in the description | major, 1.4.2 → 2.0.0 |
| `docs:`, `test:`, `refactor:`, `build:`, `ci:`, `chore:`, `style:`, `revert:` | none; they ship with the next release |

`.github/scripts/next-version.sh` prints what the next release would be. The workflow builds and checks everything,
then publishes the image to GHCR and an immutable GitHub release with that tag. A published release, its files and its
tag can never change, so a mistake is fixed by a new release. If a build fails, nothing is published and the next
merge tries that version again.

Dependabot opens weekly updates, with minor and patch updates grouped into one pull request per ecosystem. Those turn
on auto-merge, merge when **CI** and **PR title** pass, and, as `fix(deps):`, release a patch. Major updates and
GitHub Actions updates (`ci(deps):`, no release) wait for a person.

One-time setup on GitHub (the same in every repo using these workflows):

1. **Settings → General**: under **Pull Requests**, allow only **squash merging**, with **Default commit message**
   set to **Pull request title and description**; tick **Allow auto-merge** and **Automatically delete head
   branches**. Under **Releases**, tick **Enable release immutability**.
2. **Settings → Rules → Rulesets → New branch ruleset** for the default branch: **Restrict deletions**, **Block force
   pushes**, **Require a pull request before merging** (0 approvals, so Dependabot's updates can merge) and **Require
   status checks to pass** with `checks` and `title`.
3. A fine-grained personal access token with access to this repository and **Contents** and **Pull requests**
   read and write, saved under **Settings → Secrets and variables → Dependabot** as `AUTOMERGE_TOKEN`. A merge made
   with the workflow's own token wouldn't start the release workflow.
4. After the first release, make the image public: the package's **Package settings → Change visibility**.

## Documentation

User and developer documentation lives in `docs/` as Markdown, and is published to the
[documentation site](https://freereins.github.io/chef-bot/) and built into the image at `/help`. A
change people will notice needs a docs change in the same pull request. [docs/AGENTS.md](../docs/AGENTS.md) has the
writing rules and says which page covers what.

`scripts/dev.sh links` checks the links in every Markdown file with [lychee](https://lychee.cli.rs/): first the links and
anchors inside the repository, as pull requests do, then outside links too, as the weekly check does. It uses this
machine's `lychee` (`brew install lychee`) when there is one, otherwise a lychee container. Its settings are in
`.github/lychee.toml`, which the Links workflow reads too.

## Style

- File-scoped namespaces, nullable reference types on, `var` where the type is obvious.
- One top-level type per file, named after the type: `PlanStatus.cs` holds `PlanStatus`, `IPlanAccess.cs` holds
  `IPlanAccess`. This goes for small records, enums and test fakes too; nested types stay inside their parent.
  Put a comment that covers several types on each of them, or in this guide. The build enforces this:
  `src/.editorconfig` makes StyleCop's SA1402 (one type per file) and SA1649 (file name matches the type) errors.
- Public types get an XML summary that says what they are for, not how they work.
- A ternary (`a ? b : c`) picks between plain values. When a branch would `await`, return a `Task`, take a lambda
  or chain several calls, write an `if` with an early return, or set a local first: `Cookbook? cookbook = null;
  if (id is Guid wanted) { cookbook = await ...; }`. The condition may call methods; `cond ? x : throw ...` is fine.
- User-facing messages are plain sentences that say what happened and what to do next.
