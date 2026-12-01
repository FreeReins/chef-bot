# Phase 0c: use the mapper in ChefBot

Goal: ChefBot's entity↔contract mapping comes from the published `<Name>` package (name in STATUS), and most of the
hand-written `ResourceAccess/Persistence/EntityMapping*.cs` (772 lines) goes away. A missing property is now a build
error. No behaviour change.

Start only once `<Name>` is on nuget.org (STATUS says so). ChefBot's Dockerfile and CI restore from nuget.org, so a
local feed won't do.

## Steps

1. Add `<PackageVersion Include="<Name>" Version="0.1.x" />` to `Directory.Packages.props`, and
   `<PackageReference Include="<Name>" PrivateAssets="all" />` to `ChefBot.Core.csproj` (session 3 moves it to
   `ChefBot.ResourceAccess`). Dependabot then keeps it current with the other packages.
2. Add `[assembly: MapperDefaults(ToMethod = "ToContract", FromMethod = "ToEntity")]` once, so call sites don't
   change.
3. Convert the entities **one at a time**, running `scripts/check.sh` after each:
   - Add `[MapsTo(typeof(<Contract>))]` and delete `EntityMapping.<Entity>.cs`.
   - Read the old file before deleting it. Every line that wasn't a plain copy must survive as a `[MapWith]`
     converter (JSON columns, `OrderBy(i => i.Position)` on ingredients and images), a `[MapFrom]`, or a deliberate
     `[MapIgnore]`.
   - Converters go in an internal static `MappingConverters` class beside the entities.
4. A type that needs real logic stays hand-written in its own non-partial `<Entity>EntityMapping.cs`. `MealPlan`
   will, since meals that use the same recipe share one copy of it. List each one in STATUS with the reason. A
   missing *general* feature goes on the package's backlog as an issue, never as a ChefBot workaround.
5. What's left of `EntityMapping.cs` (`CopyInto`, `SyncChildren`, the JSON contexts) becomes a plain, non-partial
   static class. The `JsonSerializerContext` partials are generator-required, which is allowed.
6. Add an `EntityMappingTests` round trip: for every `[MapsTo]` entity, fill every property with a distinct value by
   reflection, map `ToContract().ToEntity()`, and compare. Ignored properties are exempt. Each hand-written mapping
   gets one explicit round-trip test.
7. Dockerfile: no change (it's a package now). Add `<Name>` to the "Used by" line in the package's README (in
   `../<Name>`, uncommitted, for the owner).

## Watch out for

- Backups serialize **entities**, which this doesn't change, so the backup format is safe. `SchemaTests`,
  `MigrationTests` and the backup tests must pass untouched.
- If the `dotnet-format.sh` hook trips over generated code, exclude the generated files; don't turn the hook off.

Done when:
- `scripts/check.sh` is clean;
- every entity is either `[MapsTo]` or listed in STATUS as hand-written with a reason;
- STATUS has the line counts for `ResourceAccess/Persistence` before and after.
