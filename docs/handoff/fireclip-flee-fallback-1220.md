# fireclip flee fallback + snap rule (branch bugfix/fireclip-flee-fallback-1220, base 9a1bd38e4d), 2026-12-20

Status: code + offline tests done; NOT built, NOT queued, NOT gated. Finish list at the end.

## Task 1: can the ON arm change anything while it "never acts"? (FireClip.cs, read, [verified] in code, [inferred] for game effects)
- `FcrRepair` (FireClip.cs ~339) is the only react-side code. With EA's plan good and the Sim not a putter-out, the only work before "stay" is `FcrPutsOut` (ice-blast `Test`, lot Sim scan; no state written) and, if EA's place is inside the radius, `FcrFlee`: `actor.CreateRoute()` probe plans (PlanToPointRadialRange 16..22 m, 19-112 ms each, sim thread, inside EA's own PlanToNearestFire call). Nothing is written to EA's route `r` unless a flee place passed every check; "stay" returns EA's plan untouched. The only effect found: sim-thread cost, repeated per reaction (134 decisions). No lock, reservation, interaction or route state change [inferred: a probe Route is a separate object; not proven that the native planner keeps no per-Sim state].
- Fix: one flee attempt per Sim and fire per 5 sim-minutes (`sFcrMemo`, `kFcrMemoMin`), a repeat is counted (7984) and EA runs unchanged.
- Not ruled out: fire-catching difference 3/20 vs 0/19 is p about 0.1; probe cost is the only candidate side effect and it changes wall time, not sim time [inferred].

## Task 2: fallback (FireClipCore.FarFloor/FarOk/FarBand/MemoFresh, FireClip.cs FcrFlee/FcrProbe)
When no place at FleeMin (broadcast radius + 1, 4-16 m): up to 3 bands tiling [floor, min) from the outside in, floor = max(5 m burn range [inferred], max(Sim distance, EA place distance) + 3 m). First band with a reachable spot (not on a burning tile, no flame near the line, proved on the probe in ea mode) is walked by a normal route (r.PlanToPoint). No new teleport. Nothing found: EA unchanged ("stay").
No flee/return cycling: the spot is farther than the Sim and EA's ring, so EA's panic loop plays there, farther from the fire; one attempt per Sim and fire per 5 sim-minutes (memo set after a far place or no place), so a re-pushed reaction runs EA's plan unchanged inside the window. Worst case: one flee per 5 sim-minutes. [inferred: the broadcaster does not re-push a running ReactToFire.]
Switches: none new (under kFireClip / kFireClipHh as before, household included: a normal walk is no teleport). Counters 7983 far, 7984 memo skip (by hand, fixes-7983).

## Snap rule (coordinator point from Duet's review)
FireClip.cs FcpFallback (~222): `stalled` = EA's plan succeeded but the walk ended > reach from the tile; inferred from distance, not a failed route. The ladder then ended in the snap (FireReach.cs:177 `p.SnapOk`) also for household / selected / unknown-scope Sims. Fix: `FireClipCore.SnapAllowed(stalled, IsPlayerSim)`; policy SnapOk false for a player Sim in a stalled case; snap stays after a real plan failure (plansOk == 0) and for NPCs.

## Tests
`node tools/selftest/fireclip/run.ts`: 69/69. Mutants (manual loop, merger runs the official ones): 9/9 far/memo killed, SnapAllowed mutants added to the file (2). fire-round-report --selftest OK. No selftest-all run (not allowed).

## Pre-mortem
- A far place inside the radius leaves the Sim in the panic loop nearer than the radius: farther than EA's ring, not worse.
- Band probes cost up to 3 more plans once per Sim and fire per window.
- Report HOLLOW rule now counts far as acting; a lot where even bands fail stays HOLLOW/FAIL.
- Counter 7983-7984 need the agent rebuild (PatchHandlers.cs edited, not compiled).

## Static review
FcrFlee/FcrProbe keep the old order of checks (FleeOk, PathNearFire, probe proof in ea mode, ReplanStep); only the band and memo are new. Household: FcrRepair's Decide gate unchanged; no teleport added.

## Still to do (next agent)
1. Build ts3fixes + ts3agent (native/managed scripts, low priority), register builds.json `<kind>.fireclip-flee-1220` with sha256 and lineage; stage.
2. Queue: copy tools/harness/queues/v036-fireclip-rounds-1220.json, pin the new build, rounds ABBA >= 15 clean per arm + margin (~37 min per 20 rounds), a lot where the fix acts (the Baseline-BP lot failed at FleeMin; far bands should act), HOLLOW if flee+ring+far all 0; gen-fire-rounds.ts needs mustMatch `fireclip_react_far`. Smoke queue: 3 on rounds only, FAIL unless far or flee > 0. Dry-run both; report per arm actions, stuck, caught fire, deaths.
3. PLAN.md line, docs/index.md line, docs/1055 pointer.
