# Core restructure: the target and the rules

Temporary. Deleted by session 8. Run the sessions with `/restructure`; progress is in [STATUS.md](STATUS.md), and
where every type goes is in [MAP.md](MAP.md).

## Why

`ChefBot.Core` held every layer as folders, and big classes were cut into partial files (`PlanManager.*.cs` ×9,
`RecipeManager.*.cs` ×10, `ValidationEngine.*.cs` ×12, ...) to stay under 400 lines. The partials hid classes that
mix several volatilities: `PlanManager` and `RecipeManager` took 20 dependencies each, `ValidationEngine` read 7
accessors and held every area's rules, and `Mapping`, `ISettingsAccess` and `TransformationEngine` were grab-bags.

## What must not change

The HTTP routes and JSON, the MCP tool names, message identities (`[MessageIdentity]`), the database schema,
released migrations (apart from their `namespace`/`using` lines) and the backup format.

## Target projects

```
ChefBot.Contracts       public: I*Manager, request/response/message records, exceptions, ContractJsonContext, MessageQueues
ChefBot.Utilities       public: IngredientCatalog, Units, TextNormalizer, clock, options, PlanWriteLock, hashing
ChefBot.ResourceAccess  accessor contracts public, implementations internal; DbContext, entities, migrations, backups
ChefBot.Engines         only what 2+ subsystems use (see MAP.md: small on purpose)
ChefBot.Planning        PlanManager, ShoppingManager, PantryManager + their engines
ChefBot.Recipes         RecipeManager, JournalManager + their engines
ChefBot.Accounts        AccountManager + SecurityEngine
ChefBot.Operations      NotificationManager, MaintenanceManager + NotificationEngine
(package) <Name>        our own source-generated mapper, its own repo + NuGet package (phase 0); build-time only
ChefBot.Core            composition only: CoreRegistration calls each project's Add*(), Wolverine setup, error policies
ChefBot.Api             references ChefBot.Contracts + ChefBot.Core only
tests/ChefBot.Core.Tests  one test project; folders Planning/ Recipes/ Accounts/ Operations/ Shared/ Fakes/
```

References only point down: subsystem → Engines → ResourceAccess → Contracts, Utilities. A subsystem never
references another subsystem: managers in different subsystems react to each other through messages, as before.

## Rules

- **No hand-written `partial`.** Only a source generator may require one (`[LoggerMessage]`, `[GeneratedRegex]`,
  EF migrations), and then it stays in one file. A class over 400 lines is split **by responsibility into a new
  class** with its own name, never into `<Type>.<Area>.cs` files.
- **Placement:** a type lives in the lowest project all its users can reference, and no lower. One subsystem using
  it means it lives in that subsystem.
- **Namespaces** match folders: `ChefBot.<Project>[.<Folder>]`, e.g. `ChefBot.Planning.Engines`,
  `ChefBot.ResourceAccess.Contracts.Services`. Inside a subsystem project: `Managers/`, `Engines/`,
  `Engines/Contracts/`, `Mapping/`.
- **Validation:** `ChefBot.Engines.ValidationEngine` keeps only the shared load-or-throw lookups. Each subsystem has
  one or more `<Area>ValidationEngine` (MAP.md §4). Engines named `*ValidationEngine` are the only engines that take
  accessors. A manager may take both the shared one and its own.
- **Mapping:** each subsystem has a `<Subsystem>Mapping` static class (split further by aggregate if one grows,
  e.g. `RecipeMapping`, `JournalMapping`). Mappers shared by 2+ subsystems go in `ChefBot.Engines/Mapping/`.
- **Visibility:** contracts in lower projects are `public`; implementations are `internal`. Each project exposes one
  `public static IServiceCollection Add<Project>(this IServiceCollection)` in `<Project>Registration.cs`.
  `Directory.Build.props` adds `InternalsVisibleTo ChefBot.Core.Tests` to every `src/` project.
- **Settings:** `ISettingsAccess` becomes one accessor per area (see MAP.md), on the same tables.
- **Migrations** live in `ChefBot.ResourceAccess/Persistence/Migrations`. Only `namespace`/`using` lines may change
  in released ones. Add migrations with `--project src/ChefBot.ResourceAccess`.
- **Endpoints/handlers/MCP tools** keep their routes and names; only the injected `I*Manager` changes. Each still
  calls exactly one manager.

## How a session works

See the `/restructure` skill (`.claude/skills/restructure/SKILL.md`).
