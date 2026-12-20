# gap2 rerun5 (2026-12-20): agent 1 stopped at context cap (triage done, NO code yet, no build, no queue, no chain)

Branch bugfix/gap2-rerun5-1220 from dev/bugfix/gap2-rerun4-1220 (f21f2ea68), worktree C:/ts3wt/gap2-rerun5-1220 (no game-copy junction yet).
Logs: C:/ts3wt/gap2-rerun4-1220/probe-out/queue/clouding-gap2-rerun4-1220-2026-12-20-gap2-*.log (+ -ts3native.log). Machine noise high (other CPU 17.6%), correctness only: not the cause.
`git fetch dev bugfix/gapb2-rerun4-1220` failed: "couldn't find remote ref bugfix/gapb2-rerun4-1220" -> check the real branch name (`git ls-remote dev | grep gapb2`) before merging the E3 fix.

## Verdicts
1. **gap2-claims-tied = OUR BUG (unloaddesimhomewake loop), priority.** ts3native.log: 48x `clouded-desim: far-wake-home sim=Connor Frio|Jared Frio (home in, unloaddesimhomewake)`.
   Loop on lot 0x6C11001C82372890 (secondpass feed): far-take x2 -> `recloud refused ...: a household lives here (desim kept: far in flight 2)` -> far-held -> far-confirm ->
   far-wake-home (home never went out, CbIndex<0) -> retry take again ... Without the switch the retry after far-confirm cloud the lot (rerun3 passed tied-control).
   Then step 22 control `recloud refused lot=0x6C11001C82372890: near a household Sim`, step 23 `WRONG: Connor Frio body False, lot loaded True, taken False` -> step failed; home-wake steps 31+ never ran.
   **Fix (not written yet):** wake only on a real page-in (home seen OUT since the take, then IN). FarSimT4.cs Ft4Frame ~line 264: add `static readonly HashSet<ulong> sUhHomeOut` (FarTake.cs next to sUhNoPh line 46);
   each frame for a held sUhNoPh id: if CbIndex(hid) >= 0 add id; `HomeInWake(noPh, on, hid, homeOut, sUhHomeOut.Contains(id))` adds `&& wasOut`; remove id where sUhNoPh.Remove (FarSimT4.cs:127) and clear in UhReset (FarTake.cs:236).
   UnloadDesimCore.cs:122 signature + mutant comment ("only after the home was out"); tools/selftest/unloaddesim/UnloadDesimTest.cs:288-292 add the wasOut arg + case "home never out (refused re-cloud): no wake". Household/unknown scope untouched (MustWake path).
2. **gap2-destroy-gate = HOLLOW (agent handler).** choose picked Jamie Jolina (`would ... accept`), recloud phase used picked:1 = Jamie, then step 43 `npc_home_recloud {"phase":"recloud-here","sim":"picked:1"}: ERROR ... Artie Page refused (household, selectable or no own home lot)`:
   picked:1 resolved to another Sim after Jamie's home clouded (Util.cs:66 picked resolution / ReproHandlers.cs:790-830). native-defer src=ourdestroy never reached. Check how Util.Picked resolves a Sim whose CreatedSim/home went out.
3. **gap2-festival = HOLLOW** (not yet read in detail): `festival-out` 1 of 3, festival-due/kick/in 0. Read the festival log case 2/3 steps (rerun4 added second 0:00 jump + bounded festival-state wait).
4. **gap2-far-away = HOLLOW**: `recloud_free ... hollow repro: every home blocked: 0x6C11001C82372890 paged back in: guard-E3 (after flush)` + others `situation_clear refused: ["lot: unknown scope (no household)"]` (Buster Clavell GroupingSituation Central Park). Merge the gapb2 E3 fix (MgObjects own-cascade skip); note 0x...2890 is the same lot the claims-tied loop churned.

## Still to do (agent 2)
Code fix 1, destroy-gate picked fix, festival triage, merge E3 fix; EA build (TS3_REF_DIR + TS3_BUILD_DIR absolute, game-copy/assemblies-ea169, junction first), builds.ts add, refs-resolve-check 0;
queue clouding-gap2-rerun5-1220.json (gateBranch bugfix/gap2-rerun5-1220), fix-ledger, regexCases, dry run; selftest-all, gate-check + gate stamp check, push, chain after tail, autoshare (unique folder), rc4-ea-handoff.md top line, PR #3.
