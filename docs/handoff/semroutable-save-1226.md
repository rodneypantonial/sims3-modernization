# semroutable-save-1226: handoff (work done, 2026-12-26)

Branch `bugfix/semroutable-save-1226` from 489dc1f45. Not pushed, not merged, no game run, no gate, no build registered. Cause inferred (docs/1016 last section).

- Done: fix + kept v0.3.6 bodies; `waitinglocals`, `savestackglue`, `hookbodies` pass (123 no-sleep proofs not re-verified in `waitinglocals`: no callgraph index in the worktree). Build for tests: `TS3_REF_DIR=<main checkout>/game-copy/assemblies`.
- Open: `UfPre`/`UfArrive` lines in known-offenders.txt are stale (tool says `ok`); left as asked.
- Open: base 489dc1f45 has a stale generated `CheckLiveMap.cs` (a build adds `case "spotwaithold"`); not committed here.
- Open: selftest-all, gate-check, `ssremap --dll --old` not run.
