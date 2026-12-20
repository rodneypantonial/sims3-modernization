# Handoff: gapb2 rerun4 lane (2026-12-20), branch bugfix/gapb2-rerun4-1220, worktree C:\ts3wt\gapb2-rerun4-1220

Agent 2 stopped at the context cap. Logs: C:\ts3wt\gapb2-rerun3-1220\probe-out\queue\clouding-gap-b2-rerun3-1220-2026-12-20-gapb2-*.

## Done (committed, NOT built, NOT selftested)
- generic-decay HOLLOW = OUR BUG (ModGuard E3 lacks the E5 own-cascade skip). Native log: 9/9 `recloud: guard act=flush entry=E3 by=ea phase=D lot=0x0908001D21C2C960`,
  each in the tick after the first `class=SoilAutoPlantApple ... by DrPlDestroyHook.Destroy`; then `frozen cancel step=drop ms=1462-2197 max-slice-ms 5.4-7.2 why=guard-E3`.
  ms = wall time start->cancel over 4 ticks, not a hitch. Fix: mods/ts3fixes/src/ModGuard.cs MgObjects skips noted kids (sFpoOwn) with an owner's Dispose on stack
  (ModGuardCore.OwnCascade), counter 9579 (registry line updated); remaining hits log `recloud: guard obj entry=E<n> a= b= noted= caller=`. docs/402 sec. 11, index line.
  Cascade cause is [inferred] (deterministic order); next run's `guard obj` line proves it (noted=00 = wrong guess).

## Done by agent 3 (2026-12-20)
- EA build `ts3fixes.package.gapb2-rerun4-1220-ea169` (source 6e376033a, sha256 prefix fb24e4bc0f8d, row in builds.json, file in the main checkout game-copy). TS3_BUILD_DIR=C:/ts3wt/gapb2-rerun4-1220/build/r4-ea169. refs-resolve-check vs assemblies-ea169: 0/0/0/0.
- tools/selftest/modguard/run.ts: pin for the MgObjects own-cascade skip (9579) + 2 wiring mutants; the old E5 mutant anchor made unique (it matched MgOwnCascade first); dying-object pin allows the new line breaks. `run.ts --mutate`: core ok, 69/69 mutants caught, wiring ok. selftest-all NOT run yet.
- Counter 9579 read-back: the agent exports NO raw slot near 95xx (PatchHandlers.cs raw ranges: 1345-1376, 1500-1507, 2700-2799, 3052-3054, 3982-3997, 4017-4035). Options: (a) add `for (int i = 9578; i < 9580 ...) r["slot" + i]` in mods/ts3agent/src/plugin/Handlers/PatchHandlers.cs + rebuild the EA agent package (rerun3 agent is gapb2-rerun3-1220-ea169), or (b) read-back by log only (`recloud: guard obj` line absence + no `why=guard-E3`). (a) preferred; brief asks for 9579 read-back.

## To do (in order)
1. (done above) next: 9579 agent export (a), then step 2.
2. homeskeep repro (tools/harness/repros.json id clouded-desim-return-homeskeep-sv, line ~335855): 3 identical recloud-npc steps then pause/returns/save.
   All 3 refused `(retry)` (near-route Sim Bessie Clavell). Change: more tries (e.g. 6) with waitS ~5 between, and check the harness supports a soft step / retry
   so a refused try does not end the job; pause right after the first `recloud out`. Do not touch refusal rules.
3. lot-limit `load lot=0x6C11001BA7277F80 ms=15029 limit-ms=15000` (homeskeep native l.3300): not decided. Compare job -machine.jsonl other-CPU + other EA loads of that lot tonight; no loosening without evidence + doc line.
4. Simis Bachelor farsimt4 conflict: other agent's; must stay a FAIL signal.
5. Queue clouding-gap-b2-rerun4-1220.json (copy rerun3, repin ts3fixes, gateBranch = lane), fix-ledger, regexCases, dry run; selftest-all; gate-check; push; chain after tail; autoshare; rc4-ea-handoff.md top line; PR #3.
