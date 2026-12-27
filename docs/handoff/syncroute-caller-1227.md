# Handoff: sync-plan burst caller diagnostic (2026-12-27)

State: code and queue committed. NOT built, NOT selftested, NOT gated, NOT run (game chain was running).

- Diagnostic (`plandeadline.cpp`, `PdBurstNote`): on with `[RouteAsync] LogFallbackCaller > 0`. Lines, at most 20 per minute:
  - `sync burst first: t=<tick ms>, plan <ms> ms, frame <n> plans <ms> ms, caller <A < B>` (first over-cap plan of a Simulate iteration)
  - `sync burst frame: t=<tick ms>, <n> plans <ms> ms, <n> over cap, <n> unlisted, top callers | <n>x <ms> ms <A < B>` (iteration end, 2+ over cap or > 1 s)
  - Caller = script frame records of the sim thread (`FbStackText`, 6 frames). "over cap" = old cap of an exempt plan, else the deadline.
  - Counts only plans with a PlanDeadline session.
- Sync ceilings for unknown / seen scope NOT changed: docs/1024 ("Kept on purpose": a KindDeadlines cut ends in a teleport, so scope 0, 1 stay exempt, seen NPC keeps 2 s) and docs/264 §2 / §4 keep them. Changing it needs Rodney.

Next, after the chain ends (from the worktree):

1. `native/ts3native/build.cmd C:/ts3wt/syncroute-caller-1227/native/ts3native/out` (runs the native selftest, includes `TestSyncBurst`)
2. copy `out/ts3native.asi` to `game-copy/ts3native.asi.syncroute-1227-steam167`
3. `node tools/builds.ts add game-copy/ts3native.asi.syncroute-1227-steam167 --name ts3native.asi.syncroute-1227-steam167 --commit <sha> --lineage v037into --note "sync burst caller diagnostic, NOT RUN"`
   Check the lineage repin does not move the gated v037into queues onto this build (add `--no-repin` if `add` repins).
4. `node tools/selftest-all.ts`, then `node tools/harness/gate-check.ts --branch bugfix/syncroute-caller-1227`
5. queue `tools/harness/queues/syncroute-caller-1227.json` (dry-run first; RUN FIRST). The ini and fixes pins stay on v037into-1227-steam167.
