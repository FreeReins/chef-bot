# Session 8: finish

Goal: tests, docs and agent tooling describe the new shape, and the temporary restructure files are gone.

## Steps

1. **Tests:** move the test files into folders per MAP §7 (`mv` + `sed` for namespaces). Add
   `NoPartialsTests` (scan `src/**/*.cs` outside `obj/` and `Migrations/` for `partial (class|record|struct)`, and
   allow a file only when it also has `[LoggerMessage` or `[GeneratedRegex`). Change FileSizeTests' advice to:
   "split by responsibility into a new class (see CONTRIBUTING 'Where things go'); never into partial files".
2. **AGENTS.md:** rewrite the layer rules around projects. Add a table: subsystem → project → managers → test
   folder (`scripts/check.sh Planning`). Drop the "partial files by area" sentence. Make "Check your work" lead
   with `scripts/check.sh`, keeping the raw `dotnet build`/`dotnet run --project tests/ChefBot.Core.Tests` line,
   since the eval checks for it. Mention the `scout` agent for finding code. Aim to make the file shorter than
   before: project references now enforce what prose used to explain.
3. **Nested AGENTS.md**, ≤20 lines each, in `src/ChefBot.{Planning,Recipes,Accounts,Operations}/`: what the
   subsystem owns, its managers, the events it publishes and handles, its rules (e.g. Planning: `ReconcileAsync`,
   `PlanWriteLock`), and its test filter. The root AGENTS.md points to them.
4. **CONTRIBUTING.md** "Where things go": a project table replaces the folder table. Placement rule, validation
   and mapping rules, and the no-partials rule (README.md here has the wording). **docs/developers/**:
   architecture.md (mermaid diagram + Size section), testing.md, planner.md, adding-a-recipe-site.md (new paths),
   building-and-releasing.md, plus a short note on the `<Name>` mapper package and `[MapsTo]`/`[MapIgnore]`/`[MapWith]`, linking its README. Follow `docs/AGENTS.md` / the `update-docs` skill.
5. **Skills:** `add-core-operation` (a "which project/manager" step, new paths), `add-stored-entity`
   (`src/ChefBot.ResourceAccess`, `BackupTables`, `[MapsTo]` on the entity instead of a mapping file), `.claude/hooks/guard.sh` messages.
6. **Evals:** update `evals/agents-md/tasks/*.yaml` that name old paths (check-work, entity-change, plan-change,
   run-one-test-class). Then follow `.claude/skills/tune-agents-md/SKILL.md` and compare with
   `evals/agents-md/baseline.yaml`. Report the token cost and pass rate before and after.
7. `podman build -t chefbot-check .` once (default target).
8. **Clean up:** delete `.claude/restructure/` and `.claude/skills/restructure/`. Remove the restructure memory
   pointer (the memory file and its MEMORY.md line).

Done when: `scripts/check.sh` is clean, the eval is no worse than baseline, `grep -rn 'partial' AGENTS.md CONTRIBUTING.md docs/developers`
finds nothing about splitting classes, and the owner has clicked through the app once (`./dev.sh`, run by them).
