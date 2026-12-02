# AGENTS.md

ChefBot is a self-hosted .NET 10 meal planner: Wolverine HTTP API, EF Core on PostgreSQL, and a Svelte 5 page
in `src/ChefBot.Web/`. [CONTRIBUTING.md](CONTRIBUTING.md) is the full guide; read its "Where things go" before
adding a class. Before changing the web page, read [src/ChefBot.Web/AGENTS.md](src/ChefBot.Web/AGENTS.md); before
changing the docs in `docs/`, read [docs/AGENTS.md](docs/AGENTS.md).

## Check your work

```sh
scripts/check.sh                  # build + all tests: one line when clean, only the problems otherwise
scripts/check.sh ShoppingTests    # build + one test class
scripts/check.sh --build          # build only
```

It wraps `dotnet build ChefBot.slnx` and `dotnet run --project tests/ChefBot.Core.Tests`; prefer it, since their raw
output is long. A change is done when the build has no warnings and the tests pass. To find code without reading
whole files, use the `scout` agent.

The Core restructure into subsystem projects is in progress: `/restructure` runs its next session, and
`.claude/restructure/STATUS.md` shows where it is. Don't run `./dev.sh`, `./dev.sh test`,
`./dev-fresh.sh` or `dotnet watch`: they never exit. Don't check work with `podman build --target test`.

## Checklists

For a new stored table, a new manager operation or endpoint, a new web screen, or a docs change, follow
`.claude/skills/add-stored-entity`, `add-core-operation`, `add-web-screen` or `update-docs` (`SKILL.md` in each).

## Rules the code doesn't make obvious

- `ChefBot.Core` is layered and calls only go down: endpoints and handlers call one manager
  (`src/ChefBot.Contracts/Services/I*Manager`); managers call engines and accessors; only the `*ValidationEngine`s
  among engines call accessors. No manager calls a manager, no engine calls an engine. `ArchitectureTests` enforces it.
- `ChefBot.Contracts`, `ChefBot.Utilities`, `ChefBot.Engines` and `ChefBot.ResourceAccess/Contracts/` are `public`;
  everything else is `internal` apart from each project's `*Registration`. Records in `src/ChefBot.Contracts/Messages/`
  are the HTTP JSON: keep their shapes stable, give public types an XML summary.
- Accessors take and return the contracts in `src/ChefBot.ResourceAccess/Contracts/Messages/`, never EF entities. Managers
  commit once through `IMessageAccess.CommitAsync`.
- Managers react to each other only through messages: `IMessageAccess.PublishAsync`, handled in
  `src/ChefBot.Api/Messaging/<Message>Handler.cs` (or `<Message><Subscriber>Handler.cs` when an event has several),
  which calls the other manager. Each handler names its queue with `[StickyHandler(MessageQueues.…)]` and must be
  safe to run twice. Handlers log expected failures and never retry by hand: retries and dead-lettering come from
  the error policies in `CoreRegistration`. Every message gets a `[MessageIdentity("chefbot.<name>.v1")]`, is
  listed in `ContractJsonContext`, and only gains fields; a breaking change is a new `.v2`.
- Ingredient needs come only from `MealRequirements`. Anything that changes a plan goes through `PlanManager`,
  which ends with `ReconcileAsync` so leftovers and the shopping list stay in step, or publishes an event whose
  `plans`-queue handler calls `CatchUpAsync` (`MealAdded`).
- Admin-only endpoints use `[Authorize(Policy = Sessions.AdminPolicy)]`; managers don't check roles.
- The schema comes from EF Core migrations, applied at startup. After changing an entity, add one:
  `dotnet tool restore`, then `dotnet ef migrations add <Name> --project src/ChefBot.ResourceAccess --output-dir
  Persistence/Migrations`, and change the new class from `public` to `internal`. Never edit or delete a
  migration that has been released. A new stored entity also goes in `BackupTables.All`.
- ChefBot ships as one container (and a Windows app) that runs its own PostgreSQL (`src/ChefBot.Api/Database/`):
  never add a second container or volume. Files ChefBot writes go under `Data:Root` via `CoreRegistration.StoragePath`.
- A setting people should change goes in `deploy/podman/chefbot.env.example`. A port: update the unit in
  `deploy/podman/install.sh`, `deploy/compose/compose.yaml`, `deploy/windows/Package.wxs`, and the install guides in
  `docs/getting-started/`. An
  HTTP API change: update `docs/reference/api.md`. A user-visible change: update its page in `docs/` (see
  `docs/AGENTS.md`, which maps features to pages).
- User-facing messages are plain sentences saying what happened and what to do next.

## Tests

TUnit, beside the existing ones in `tests/ChefBot.Core.Tests/`: engines directly, managers with the `Fake*`
accessors through `TestCore` (`new TestCore().PlanManager()`). Assertions are awaited:
`await Assert.That(actual).IsEqualTo(expected);`.

## Reading the code cheaply

- Skip `README.md` and `docs/` unless editing them; `docs/AGENTS.md` says which page covers what. Skip
  `node_modules/`, `bin/`, `obj/` and `TestResults/`.
- In Core, start from the manager interface in `src/ChefBot.Contracts/Services/`, then open only the engines and
  accessors that manager uses. Big classes are split by area into `<Type>.<Area>.cs` partial files
  (`PlanManager.Shopping.cs`): open only the area you need. Files stay under 400 lines (`FileSizeTests`).
- The web page is one component per screen: `src/ChefBot.Web/src/tabs/<Tab>.svelte` (Recipes.svelte, ...),
  `screens/` for setup and sign-in, `settings/<Section>Panel.svelte`.
- `config/ingredients.json` is a large catalog. Search it; don't read it whole.

## Style

File-scoped namespaces, nullable reference types, `var` where the type is obvious. One top-level type per file,
named after it, in its layer's folder, with the namespace matching the folder. The build and
`.claude/hooks/dotnet-format.sh` report mistakes.

To measure and tune this file, follow [.claude/skills/tune-agents-md/SKILL.md](.claude/skills/tune-agents-md/SKILL.md).
