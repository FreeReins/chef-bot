# Session 3: foundation projects

Goal: `ChefBot.Contracts`, `ChefBot.Utilities` and `ChefBot.ResourceAccess` exist. Managers and engines still sit
in `ChefBot.Core`. No behaviour change. MAP.md §1–2.

## Steps

1. Create the three csproj files (copy the shape of `src/ChefBot.Core/ChefBot.Core.csproj`; move only the package
   references each needs). Add them to `ChefBot.slnx`. Add
   `<InternalsVisibleTo Include="ChefBot.Core.Tests" />` for every `src/` project in `Directory.Build.props` (and
   drop it from Core's csproj).
2. Move the folders with `mv`. Rewrite namespaces and usings across `src/` and `tests/` with one `sed` script per
   rename in MAP §2 (`ChefBot.Core.Managers.Contracts` → `ChefBot.Contracts`, and so on). Do the longest prefixes
   first.
3. Visibility: Utilities types and ResourceAccess `Contracts/**` become `public`; ResourceAccess implementations
   and `Persistence/**` stay `internal`. Add `ResourceAccessRegistration.AddResourceAccess()` (DbContext and
   accessor registrations taken from `CoreRegistration`), and the same for Utilities if it registers anything.
   CoreRegistration keeps Wolverine setup and calls them.
4. `ChefBot.Core.csproj` references the three with `PrivateAssets="all"`. `ChefBot.Api.csproj` references Contracts
   and Core. Build: anything in Api that now fails to compile used an internal type. Fix it in Api without widening
   visibility, or note it in STATUS.
5. Move the `<Name>` mapper `PackageReference` from Core to `ChefBot.ResourceAccess` (name in STATUS). Split the remaining
   partials in ResourceAccess (MAP §2 table): BackupAccess, AiAccess. EntityMapping was handled in phase 0.
6. Split `ISettingsAccess` into the 8 accessors in MAP §2. Update the manager constructors (each takes only the
   settings accessors it uses), `FakeSettings` (implements all 8) and `TestCore`.
7. `Dockerfile` lines ~30–32: COPY each new csproj before `dotnet restore`.
8. Replace `--project src/ChefBot.Core` in the `dotnet ef` commands with `--project src/ChefBot.ResourceAccess` in
   AGENTS.md, CONTRIBUTING.md and `.claude/skills/add-stored-entity/SKILL.md`. Check that
   `dotnet ef migrations list --project src/ChefBot.ResourceAccess --no-connect` runs (try `--startup-project`
   if the design-time factory needs it).
9. ArchitectureTests: point `In(...)`/`IsAccessor` at the new assemblies and namespaces. Rewrite
   `Only_the_contracts_and_the_registration_are_public` for Core. Add `Project_references_only_point_down`, which
   reads each assembly's `GetReferencedAssemblies()` and checks them against the MAP §1 table.

## Watch out for

- Migrations: change only the `namespace`/`using` lines (`git diff -M` on them shows only those lines).
  `MigrationTests` and `SchemaTests` must pass.
- `ContractJsonContext` and `[MessageIdentity]` keep the JSON and stored messages stable. `JsonShapeTests` must
  pass unchanged.
- `SecretBox`, `PublicWeb` and `DatabaseUpgrade` live in ResourceAccess. Check what Api uses from them (HTTPS/
  database startup) and expose it through Core's registration, not by making Api reference ResourceAccess.
- The `.claude/hooks/dotnet-format.sh` hook only fires on Edit/Write. After the sed moves, run
  `dotnet format style <proj> --diagnostics IDE0005 IDE0130 --severity warn -v q` once per project.

Done when: `scripts/check.sh` is clean and `git diff --stat -M` shows the moves as renames.
