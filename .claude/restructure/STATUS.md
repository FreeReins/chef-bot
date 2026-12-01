# Restructure status

One line per session. `/restructure` does the first unchecked one, top to bottom (phase 0a–0c come before 2). Add notes for the next session under it:
surprises, deviations from MAP.md, or "resume from …" if a session stopped early.

- [ ] 0a. Mapper package: new MIT repo `../<Name>`, generator + tests → [sessions/0a-mapper-package.md](sessions/0a-mapper-package.md)
- [ ] 0b. Mapper package: pack, CI, coverage, NuGet release, README, funding → [sessions/0b-mapper-release.md](sessions/0b-mapper-release.md)
- [ ] 0c. Use the mapper in ChefBot (after it's on nuget.org) → [sessions/0c-adopt-mapper.md](sessions/0c-adopt-mapper.md)
- [x] 1. Groundwork: this folder, MAP.md, `/restructure` skill, `scripts/check.sh`, `scout` agent (permission allowlist left to the owner)
  - Baseline: 578 tests, 0 warnings, 20,756 lines in ChefBot.Core.
  - Owner approved MAP.md, and decided several managers per subsystem are fine.
  - Decided: our own source-generated mapper as a **standalone NuGet package** (its own MIT repo beside chef-bot,
    README, CI, coverage, Buy Me a Coffee funding), reused by ChefBot now and Invy later. Name chosen in 0a.
- [ ] 2. Trim boilerplate: `Rule` guards, commit-with-events → [sessions/2-trim.md](sessions/2-trim.md)
- [ ] 3. Foundation projects: Contracts, Utilities, ResourceAccess → [sessions/3-foundation.md](sessions/3-foundation.md)
- [ ] 4. Untangle shared code in place; ChefBot.Engines → [sessions/4-untangle.md](sessions/4-untangle.md)
- [ ] 5. Accounts + Operations projects → [sessions/5-accounts-operations.md](sessions/5-accounts-operations.md)
- [ ] 6. Recipes project → [sessions/6-recipes.md](sessions/6-recipes.md)
- [ ] 7. Planning project → [sessions/7-planning.md](sessions/7-planning.md)
- [ ] 8. Finish: tests, docs, AGENTS.md, skills, evals, clean up → [sessions/8-finish.md](sessions/8-finish.md)
