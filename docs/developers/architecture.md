# Architecture

ChefBot is a web page, an API and a back end split into projects, over one PostgreSQL database. The back end is split
by what changes for different reasons, and calls only go down.

```mermaid
flowchart TB
  web["ChefBot.Web<br/>Svelte 5 page"] -->|JSON over HTTP| api
  mcp["AI assistants"] -->|MCP /mcp| api
  subgraph api["ChefBot.Api"]
    endpoints["Endpoints/"]
    handlers["Messaging/ handlers"]
    tools["Mcp/ tools"]
  end
  api -->|"I*Manager interfaces (ChefBot.Contracts)"| subsystems
  subgraph subsystems["Subsystems: managers + their engines"]
    planning["ChefBot.Planning<br/>plans, shopping, pantry"]
    recipes["ChefBot.Recipes<br/>library, imports, journal"]
    accounts["ChefBot.Accounts<br/>people, sign-in, tokens"]
    operations["ChefBot.Operations<br/>inbox, reminders, backups, AI"]
  end
  subsystems --> engines["ChefBot.Engines<br/>what 2+ subsystems share"]
  subsystems --> access
  engines --> access["ChefBot.ResourceAccess<br/>database, web, webhook, backups, config files"]
  access --> base["ChefBot.Contracts, ChefBot.Utilities"]
  access --> db[("PostgreSQL")]
  access --> outside["Webhook, to-do apps,<br/>recipe sites, backup folder"]
```

`ChefBot.Core` sits between the API and the subsystems: it only wires them together (`CoreRegistration`) and sets up
the message bus. Subsystems never reference each other; they react to each other through
[messages](messaging-and-scheduling.md).

## The projects

| Project | Holds |
|---|---|
| `ChefBot.Contracts` | The manager interfaces, the records that are the HTTP JSON and the messages, the exceptions |
| `ChefBot.Utilities` | The ingredient catalog, units, text, clock, settings options, `Rule` guard clauses |
| `ChefBot.ResourceAccess` | Accessors, EF Core entities and migrations, backups |
| `ChefBot.Engines` | Only what two or more subsystems use: shared lookups, `MealRequirements`, `AiModelEngine` |
| `ChefBot.Planning` | `PlanManager`, `PlanViewManager`, `PlanSettingsManager`, `ShoppingManager`, `PantryManager` |
| `ChefBot.Recipes` | `RecipeManager`, `RecipeImportManager`, `RecipeSuggestionManager`, `JournalManager` |
| `ChefBot.Accounts` | `AccountManager` |
| `ChefBot.Operations` | `NotificationManager`, `MaintenanceManager` |
| `ChefBot.Core` | `CoreRegistration`: composition, message bus, error policies |
| `ChefBot.Api` | The core's clients: HTTP endpoints, message handlers, MCP tools, sign-in, HTTPS, live updates, the bundled PostgreSQL. Serves the web page |
| `ChefBot.Web` | The web page, a thin client over the API |

## The layers

The design follows *volatility-based decomposition*: each layer hides a different kind of change.

- **Managers** hide *how a use case runs*: they load through accessors, hand data to engines, save, commit once and
  publish events.
- **Engines** hide *how the work is done*: choosing a week, building a shopping list, ranking swaps, reading recipe
  files and pages, checking rules. They take everything as arguments, so they test without a database.
- **Resource accessors** hide *where things live*: PostgreSQL through EF Core, the web, the webhook, the backup folder,
  the JSON catalogs. They take and return plain contracts, never EF entities.
- **Utilities** (ingredient catalog, units, text, clock) can be used by any layer.

Rules that keep it this way:

- Project references only point down, so the compiler refuses a call the wrong way. Inside a project, no manager calls
  a manager, no engine calls an engine, and only the `*ValidationEngine`s read through accessors.
  [`ArchitectureTests`](https://github.com/FreeReins/chef-bot/blob/main/tests/ChefBot.Core.Tests/Shared/ArchitectureTests.cs)
  fails the tests when a call goes the wrong way.
- An endpoint, handler or MCP tool calls one manager.
- One way to do each thing: ingredient needs come only from `MealRequirements`, and every plan change goes through
  `PlanManager`, which ends with `ReconcileAsync`. See [The planner](planner.md).

Contracts in the lower projects are public; implementations are internal. The records in
`ChefBot.Contracts/Messages/` are the HTTP JSON bodies, so their shapes are kept stable.

[Where things go](https://github.com/FreeReins/chef-bot/blob/main/CONTRIBUTING.md#where-things-go) in CONTRIBUTING.md has the full table.

## Mapping

Entities are mapped to the accessors' plain contracts by [Castaway](https://github.com/FreeReins/Castaway), a source
generator: `[MapsTo(typeof(Recipe))]` on an entity writes the mapping at build time, `[MapIgnore]` leaves a property
out and `[MapWith]` names a converter. Attributes such as `[MapFromParent]` and `[MapOrderBy]` cover a parent's
children, so no entity is mapped by hand. Each subsystem's `Mapping/` folder turns those contracts into the public responses.

## Why one process

Some state lives in memory in the one ChefBot process: the plan write lock, the live update stream and the HTTPS
policy. That's fine for one ChefBot per database, which is what a household needs. Running two would need a PostgreSQL
advisory lock, LISTEN/NOTIFY and a broadcast respectively.

## Size

No source file is over 400 lines (`FileSizeTests`). A class that grows past that is split by responsibility into a
new class with its own name, so a change usually means opening one small file.
