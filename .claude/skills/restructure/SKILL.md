---
name: restructure
description: Do the next session of the ChefBot.Core restructure (subsystem projects, no partial classes). USE FOR: "/restructure", "continue the restructure", "next restructure session". DO NOT USE FOR: other refactors or feature work.
---

# Next restructure session

Temporary skill. Session 8 deletes it.

1. Run `git status --short` (and, for phase 0 sessions, also in `../<Name>` once it exists). If anything is
   uncommitted, stop. Tell the owner the last session's work needs reviewing
   and committing first. Never commit yourself.
2. Read `.claude/restructure/STATUS.md`. The first unchecked line is this session. If the line above it has a
   "resume from …" note, continue from there.
3. Read `.claude/restructure/README.md` (the target and rules) and **only** this session's brief in
   `.claude/restructure/sessions/`. Read the MAP.md sections the brief names, not the whole map unless needed.
   Don't read the other briefs.
4. Work through the brief's steps in order:
   - Move files with `mv`, and rewrite namespaces/usings with `sed` over `src/` and `tests/`. Don't Read and Edit
     files just to change a namespace or a using.
   - Read only the files you are about to change. To find code, grep, or hand the search to the `scout` agent.
   - Run `scripts/check.sh --build` after each move, and `scripts/check.sh` after each step. It prints one line when
     clean.
   - Move code; don't rewrite method bodies unless the brief says so. HTTP JSON, routes, MCP tool names, message
     identities, schema and backups must not change.
5. If the context is running long, stop at the last green `scripts/check.sh`. Write "resume from step N: …" under
   this session in STATUS.md and say so.
6. When the brief's "Done when" holds: tick the line in STATUS.md and add short notes for the next session
   (surprises, deviations from MAP.md, new class names). Then give the owner:
   - what changed, in a few lines;
   - anything for them to decide;
   - a suggested commit message (`refactor: …`).
