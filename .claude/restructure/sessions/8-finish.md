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
8. **Review calls to more than one manager, with the owner.** The splits in sessions 5–7 can leave an endpoint,
   handler or MCP tool method that calls two managers. List every such method in `src/ChefBot.Api` (Endpoints,
   Messaging, Mcp): a method whose body calls through two different `I*Manager`s, counting a tool class's
   constructor-injected managers and any private helper the method calls. For each, give the file:method, the
   managers and the calls, and the options (keep it, e.g. a read-only lookup; add the method to the one manager; change
   the request, which counts as an HTTP/MCP change). Known so far: `RecipeTools.ImportRecipeFromUrl` (MCP
   `import_recipe_from_url`) resolves the cookbook name via `IRecipeManager.ListCookbooksAsync`, then calls
   `IRecipeImportManager.ImportFromWebAsync` (STATUS, session 6). Stop and let the owner decide each one; make only
   the changes they choose. Note the decisions in STATUS before step 9 deletes it, and carry any rule that comes out of
   it into AGENTS.md.
9. **Clean up:** delete `.claude/restructure/` and `.claude/skills/restructure/`. Remove the restructure memory
   pointer (the memory file and its MEMORY.md line).

Done when: `scripts/check.sh` is clean, the eval is no worse than baseline, the owner has decided every multi-manager call (step 8), `grep -rn 'partial' AGENTS.md CONTRIBUTING.md docs/developers`
finds nothing about splitting classes, and the owner has clicked through the app once (`./dev.sh`, run by them).
