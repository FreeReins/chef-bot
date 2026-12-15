# AGENTS.md

ChefBot is a self-hosted .NET 10 meal planner: Wolverine HTTP API, EF Core on PostgreSQL, and a Svelte 5 page
in `src/ChefBot.Web/`. [CONTRIBUTING.md](.github/CONTRIBUTING.md) is the full guide; read its "Where things go" before
adding a class. Before changing the web page, `docs/` or a subsystem, read the `AGENTS.md` in its folder.

## Check your work

```sh
scripts/check.sh                  # build + all tests: one line when clean, only the problems otherwise
scripts/check.sh ShoppingTests    # build + one test class
scripts/check.sh Planning         # build + one subsystem's tests
scripts/check.sh --build          # build only
```

It wraps `dotnet build src/ChefBot.slnx` and `dotnet run --project src/ChefBot.Core.Tests`, whose output is long. A
change is done when the build has no warnings and the tests pass. Use the `scout` agent to find code. Don't run `scripts/dev.sh` or `dotnet watch`
(they never exit), or `podman build --target test`.

## Where code goes

Project references only point down: subsystem → `ChefBot.ResourceAccess` → `ChefBot.Contracts`, `ChefBot.Utilities`. `ChefBot.Core` only composes them; `ChefBot.Api` holds endpoints, message handlers and MCP tools.

| Subsystem | Managers | Tests (`src/ChefBot.Core.Tests/`) |
|---|---|---|
| `src/ChefBot.Planning` | Plan, PlanView, PlanSettings, Shopping, Pantry | `Planning/` |
| `src/ChefBot.Recipes` | Recipe, RecipeImport, RecipeSuggestion, Journal | `Recipes/` |
| `src/ChefBot.Accounts` | Account | `Accounts/` |
| `src/ChefBot.Operations` | Notification, Maintenance | `Operations/` |

## Rules the code doesn't make obvious

- An endpoint, handler or MCP tool method calls exactly one manager (`ChefBot.Contracts/Services/I*Manager`).
  Managers call engines and accessors; only `*ValidationEngine`s call accessors. No manager calls a manager, no
  engine calls an engine. Engines have no non-private static members: a manager injects the engine, never reaches
  past it to the classes it is built from (`ArchitectureTests` reads method bodies, so static calls count). A subsystem never references another: managers react to each other only through messages.
- A class is data (a record, no logic) or a manager, engine, accessor or utility. Logic on data with no business rule
  goes in a `<Type>Extensions` class; business rules go in engines. Managers and mappers never call engine internals.
- Contracts are `public` with an XML summary; implementations are `internal`. Records in `ChefBot.Contracts/Messages/`
  are the HTTP JSON: keep their shapes stable.
- No hand-written `partial`: split a class over 400 lines by responsibility into a new class.
- Accessors take and return the contracts in `ChefBot.ResourceAccess/Contracts/Messages/`, never EF entities.
  Managers commit once through `IMessageAccess.CommitAsync`.
- A message is handled in `src/ChefBot.Api/Messaging/<Message>Handler.cs` (`<Message><Subscriber>Handler.cs` when
  an event has several), which names its queue with `[StickyHandler(MessageQueues.…)]`, calls one manager and is
  safe to run twice. Handlers log expected failures and never retry by hand (`CoreRegistration` has the error
  policies). Every message gets a `[MessageIdentity("chefbot.<name>.v1")]`, is listed in `ContractJsonContext`, and
  only gains fields; a breaking change is a new `.v2`.
- Anything that changes a plan goes through `PlanManager` (see `src/ChefBot.Planning/AGENTS.md`).
- Admin-only endpoints use `[Authorize(Policy = Sessions.AdminPolicy)]`; managers don't check roles.
- After changing an entity, add an EF Core migration from `src/`: `dotnet tool restore`, then `dotnet ef migrations add <Name>
  --project ChefBot.ResourceAccess --output-dir Persistence/Migrations`, and make the new class `internal`.
  Never edit or delete a released migration. A new stored entity also goes in `BackupTables.All`.
- ChefBot ships as one container (and a Windows app) running its own PostgreSQL: never add a second container or
  volume. Files ChefBot writes go under `Data:Root` via `CoreRegistration.StoragePath`.
- A setting people should change goes in `deploy/podman/chefbot.env.example`. A port: update
  `deploy/podman/install.sh`, `deploy/compose/compose.yaml`, `deploy/windows/Package.wxs` and
  `docs/getting-started/`. An HTTP API change: `docs/reference/api.md`. A user-visible change: its page in `docs/`.
- User-facing messages are plain sentences saying what happened and what to do next.

## Tests and style

TUnit, in the subsystem's test folder: engines directly, managers with the `Fake*` accessors through `TestCore`
(`new TestCore().PlanManager()`). Assertions are awaited: `await Assert.That(actual).IsEqualTo(expected);`.

File-scoped namespaces matching folders, one top-level type per file. A ternary branch never awaits, returns a
`Task`, takes a lambda or chains calls: use an `if`. The web page is one component per screen:
`src/ChefBot.Web/src/tabs/<Tab>.svelte`. `config/ingredients.json` is large: search it.

For a new stored table, manager operation or endpoint, web screen, or docs change, follow the skill
`.claude/skills/add-stored-entity`, `add-core-operation`, `add-web-screen` or `update-docs`. To measure this file,
follow `.claude/skills/tune-agents-md/SKILL.md`.
