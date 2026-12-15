---
name: add-stored-entity
description: "Add a new stored table to ChefBot: entity, contract, mapping, DbContext, backups, accessor, registration, test fake. USE FOR: new table, new entity, persist a log or journal. DO NOT USE FOR: a column on an existing entity, endpoints (add-core-operation), web screens (add-web-screen)."
---

# Add a stored entity

Edit these instead of reading them first; each step names the line to copy.
`<Name>` is the type, `<Names>` the table and DbSet.

1. `src/ChefBot.ResourceAccess/Persistence/<Name>Entity.cs`: plain properties, `Guid Id`.
2. `src/ChefBot.ResourceAccess/Contracts/Messages/<Name>.cs`: `public sealed class`, `Id = Guid.CreateVersion7()`, XML summary.
   A new enum gets `[JsonConverter(typeof(JsonStringEnumConverter<T>))]` so backups write it by name.
3. `Persistence/ChefBotDbContext.cs`: a `DbSet` after the others, and `modelBuilder.Entity<...>` with `ToTable`
   and indexes before `StoreEnumsByName`. Enum columns are stored by name automatically.
4. `[MapsTo(typeof(<Name>))]` on the entity (see `FoodMomentEntity.cs`): Castaway generates `ToContract` and
   `ToEntity` at build time. A column that isn't a plain copy gets `[MapWith]` with a pair in `MappingConverters`;
   an entity-only column gets `[MapIgnore]`, a child's parent key `[MapFromParent]`, and a contract value no column
   holds `[MapValue]` or `Inputs` on `[MapsTo]` (CONTRIBUTING.md lists the rest). `EntityMappingTests` round-trips it, checks its update method and
   translates its `ProjectToContract` to SQL.
5. `src/ChefBot.ResourceAccess/BackupTables.cs`: a line at the end of `All`
   (`new BackupTable<<Name>Entity>("<names>", BackupJson.Default.List<Name>Entity)`, with a comment
   "Empty in backups made before ..."), and `[JsonSerializable(typeof(List<<Name>Entity>))]` in
   `BackupJson.cs`. Children reached through a parent's `Include` need neither.
6. `Contracts/Services/I<Name>Access.cs` (`public`) and `<Name>Access.cs` (`internal`) in `src/ChefBot.ResourceAccess/`, shaped like `PantryAccess`:
   `ToContractList()` for lists, `contract.ToEntity(tracked)` to save over a found row, `Add(contract.ToEntity())` otherwise.
   Removing rows added in the same request: `Load` the query, then remove from `db.<Names>.Local`.
7. `ResourceAccessRegistration.cs`: `services.AddScoped<I<Name>Access, <Name>Access>();` with the other accessors.
8. `src/ChefBot.Core.Tests/Fakes/Fake<Name>.cs` with a public `Rows` list, a property on `TestCore` (`Support/`), and
   `services.AddSingleton<I<Name>Access>(<Name>)` in `TestCore.Register`.

## Example

`FoodMoment` (the food history): `FoodMomentEntity`, `FoodMoment`, `FoodMomentKind`, `IHistoryAccess`,
`HistoryAccess`, `FakeHistory`.

## Finish

Add a migration from `src/`: `dotnet tool restore`, then `dotnet ef migrations add Add<Name> --project ChefBot.ResourceAccess
--output-dir Persistence/Migrations`. Change the new class from `public` to `internal`, and read its
`Up`. Build and run the tests (AGENTS.md). Add the table to `docs/developers/data-model.md`. Existing installs get the
table when they next start, so `docs/admin/upgrading.md` needs nothing.

## Troubleshooting

- SA1402/SA1649 build error: one type per file, named after the type.
- `MigrationTests` fails: the model changed with no migration; add one (Finish).
- `ArchitectureTests` names a migration: it is still `public`.
- `SchemaTests` fails: the table is missing from `BackupTables.All` (step 5). A table that must not be backed
  up goes in that test's `NotBackedUp` with the reason.
