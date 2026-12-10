# Handoff: merge/clouded-cost-1208v (2026-12-10, WIP, usage stop)

Worktree `.claude/worktrees/merge-clouded-cost-1208v` (game-copy junction made), branch `merge/clouded-cost-1208v` from local `merge/clouded-cost-1208u` @43a37d418 (= dev 1208u head; includes bb8394f9a on top of e90aaa696).
Local branches for all 7 inputs exist (worktrees: careers-settle-1210, season-jump-1210, catchup-timed-1210, hidden-sc-1210, nested-flush-1210, reentry-audit-1210 (= native-event-defer), fpo-cascade-1210). Fetch dev needs the token helper. Late inputs sliced-stale-unit-1210 and clouded-1208t-triage-1210 were NOT on dev yet.

## Done
Nothing merged. Merge 1 (careers-settle @2907eb1e1) was started and ABORTED to leave a clean tree.

## Conflicts seen in merge 1 (agent-merge.cjs auto-resolved only PLAN.md and docs/51)
- docs/370: keep both. careers-settle's section 200 clashes with 1208u's 200 (M18 late): renumber to **201** (comments, selftest names, PLAN).
- docs/data/builds.json: keep both (careers-settle-1210 rows); validate JSON after.
- docs/index.md: line for docs/399: take HEAD (S7 text).
- native/ts3native/ts3native.cpp TS3NATIVE_VERSION: take HEAD, then bump to the 1208v string at build.
- tools/harness/repros.json (268k lines): 7 hunks at ~267667-268962, merge per repro id.
- PLAN.md: re-check after agent-merge.
- Scratch helper (keep-both/ours/theirs per file): C:/Users/rodne/AppData/Local/Temp/claude/s/370968651128/scratchpad/kb.cjs (may vanish).

## To do, in order
1. careers-settle (KeepObjects=1 tier source-default ON, note here), 2. season-jump (flip kCloudedCatchUpSeasonJump ON in source + sets), 3. catchup-seasonal-timed (kWeatherStoneBind vs stone pairing), 4. hidden-savecomplete (docs/370 199 renumber), 5. nested-flush (kCloudedArrivalDefer ON), 6. native-event-defer (kCloudedNativeEventDefer ON), 7. fpo-dispose-cascade, 8. queue edits from dev bugfix/ea-1208t-sweep-queue-1210 @bb2461b70 (drop 13 roundtrip-only requires; cost-fill require -> `started=\d+`).
After each: `node tools/agent-merge.cjs finish <branch>`; compile after keep-both in C++.
Then: build set clouded-cost-1208v (asi, ini, agent, ts3fixes + variants), builds.ts check, registry.ts check, selftest-all (watch the 2 FAILs of the native-defer lane), repin.ts with explicit glob only, dry-run all, rewind-spike via tools\harness\rewind\build.cmd, chain scripts chain-clouded-worlds-1208v.sh and chain-steam-confirm-1208v.sh in main probe-out/queue (do not start).
Note: chain clouded-worlds-1208u was running at start; do not touch.
