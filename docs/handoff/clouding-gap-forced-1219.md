# Forced repros for the three HOLLOW clouding jobs: causes found, repros NOT written yet (2026-12-19, second pass below)

Branch `test/clouding-gap-forced-1219`, from `bugfix/clouding-gap-rerun-1219` @fa0acbd6a. Claimed on PR #3. This branch holds only this file: the agent ran out of context after the cause search. No repro, queue, agent command or build exists yet, and no dry run was made. Corrects two causes in `clouding-gap-rerun-1219.md`.

Logs: chain worktree `clouding-gap-lenovo`, `probe-out/queue/clouding-gap-lenovo-1219-2026-12-19-gap2-*-ts3native.log`.

## Causes

**claims-tied.** The claim did exist; the earlier triage was wrong. [verified: log]
- `armed: tied Erin Kennedy lot=0x6C11001CBF267060 why=romance`, then `recloud refused lot=0x6C11001CBF267060: a role, situation or service refers to the lot`. The unload never reached the tie rule, so `romance:0` is the kept-lot counter, not a missing claim.
- Just before: `desimrefs: kept sim=Erin Kennedy situation=VisitSituation lot=0x6C11001CBF267060 home=0`, and the same for resident Jamie Jolina (`home=1`). Erin was a visitor there. [inferred] this VisitSituation is the reference that refused the lot; `RcFacts` was not read.

**festival.** [verified: log, CloudedRecloud.cs `RcRouteClear`, DesimRefs.cs `DhKeeps`]
- `desimrefs: kept sim=Xander Clavell situation=NpcParty lot=0x6C11001CBE300EE0 home=1`: he belongs to an NPC party at his home. He routed `near` the festival lot, not to it. `DhKeeps` never cancels such a Sim, so the lot answers `(retry)`; unchanged for 97 s.

**far-away.** [verified: repros.json, FarReproChecks.cs `FnrAwayCount`]
- Repro `far-away-sv` sets `cloudedrecloudauto` and `cloudedrecloudhomes` to false and has no step that unloads an NPC home. `FnrAwayCount` counts only removed NPCs whose home is out, so nothing in the repro makes it rise.
- Step 15 (`away-arm`) accepts `takes=0`, so the job fails one step later instead of reporting HOLLOW.

## Design of the three repros

1. **Agent command `situation_clear` (new, ts3agent; none was found in a grep of the handlers).** Args `lot` (0x id) or `festival: true`, and `types` (`NpcParty`, `VisitSituation`). It ends matching running situations through EA's own exit. Refuse the whole situation if any member or its lot is household, selected or of unknown scope: no partial clear. Answer: `ended=N refused_player=N left=N` plus type and Sim names. Ending an NpcParty can send guests walking, so poll `left=0` before the re-cloud.
2. **festival:** before each of the three `recloud-kind:festival` steps (14, 21, 26), clear situations of NPCs routing at the festival lot and poll. Proof: `recloud out lot=` for that lot. Still refused = HOLLOW.
3. **claims-tied:** after step 17 (`farnpc`), run `situation_clear` on that lot, then `tied-arm`. Proof: step 20's `romance:[1-9]`. Accept only a refusal that names the tie; `a role, situation or service` = HOLLOW. The control half (steps 21-23) must still take the same Sim.
4. **far-away:** after step 14, repeat `farnpc` + `recloud-npc` (as `far-claims-tied-sv` steps 24-25) for three homes, with `situation_clear` first. Then require `takes` + `claims` >= 3 in step 15, else HOLLOW. Homes must be out at steps 16-26. The log of this run shows that home re-clouds can also be refused for `keep <Sim>`, so pick again on a refusal.

Every changed `mustMatch` needs a matching and a non-matching line from the logs above.

## Next agent

- Link `game-copy` in this worktree (not done). Read `RcFacts` for what sets the role/situation fact before writing item 1.
- Build the agent for EA 1.69 (`TS3_REF_DIR` on EA), register it, and pin it in the queue. The fixes package and asi stay `rc1219d-fold-1219-ea169`.
- One queue: destroy-gate and owned-hold from `clouding-gap-lenovo-rerun1-1219.json` plus the three repros; preflight and `--dry-run`.
- Gate: no `gateWaived`. selftest-all 0 FAIL on the final tree, and the mutation records the first run had waived (not recorded here).

## Second pass, 2026-12-19: reading only, still nothing built

The second agent also ran out of context before writing code. No agent command, repro, queue, build, dry run or selftest exists on this branch. The facts below come from reading this tree; they correct or sharpen the design above.

**No existing command fits.** [verified: source] `LeakCensusHandlers.cs` (`LcSituations`) and `VehicleCensusHandlers.cs` only read `Situation.sAllSituations`. `service_leave_live {op: dismiss}` ends only the repairman of the player's home. `situation_clear` is needed. Reuse from ts3agent:
- `DtScope(Sim)` in `DanceFloorHandlers.cs`: null = NPC; otherwise it names active household, selectable / selected, or unknown scope. Use it for every Sim.
- `ServiceLeaveLiveHandlers.cs` as the pattern for a handler file and its `Register...` method.

**What refuses the lot (claims-tied).** [verified: `CldScriptRefs`, CloudedCensus.cs] "a role, situation or service refers to the lot" has three sources:
1. any entry of `sAllSituations` whose `Lot` is the lot, of every type, and an entry with `SituationExited` still counts;
2. a role whose `RoleGivingObject` stands on the lot;
3. a service request for the lot.

So the command must match on `Lot`, poll until no entry is left in the list (not until it is marked exited), and report roles and service requests as separate counts. It cannot clear those two. That Erin's VisitSituation was the source here is still [inferred]: the same refusal text covers all three.

**What holds the festival Sim.** [verified: `DhKeeps`, DesimRefs.cs] Any running situation except `GroupInteractionSituation` whose fields, or those of its `Child` chain (up to 16), name the Sim. Match on the named Sim here, not on `Lot`: Xander's party is at his home, not on the festival lot. A "keeps" answer is reused for 5 s (`DH.kKeepMemoS`), so wait more than 5 s after `left=0` before the re-cloud. Above 64 running situations every Sim is kept; that answer reads `situation=cap64`.

**far-away: "pick again on a refusal" does not work as written.** [verified: `RcPickNpc`, `UnloadDesimCore.NpcPick`, `UhPlaceNpc`] `farnpc` stores its home in `sRcNpcPrepared`. Until that home is out, gone or the player's, both `farnpc` and `recloud-npc` return the same home. A second `farnpc` after a refusal therefore repeats the refused lot. Options: clear what refuses that lot and retry it, or have the harness drop the prepared home after a refusal (a change in ts3fixes, so it needs a fixes build too). Use the first unless it fails in a run.

**Choosing the lot.** The lot changes per run, and a first grep of `repro.ts` showed no way to pass a step's answer into the next step (not read in full). `situation_clear` may need to find the lot itself: the festival lot from its `SeasonalLotMarker`; the `farnpc` lot from the private static `Ts3Fixes.Fixes.sRcNpcPrepared` by reflection. Refuse when it is 0.

**Step numbers.** The numbers in the design are 1-based. 0-based indices in `repros.json`: festival re-clouds 13, 20, 25; claims-tied `farnpc` 16, `tied-arm` 17, `tied` check 19; far-away `clock normal` 13, `away-arm` 14.

**Not read yet:** EA's exit for `VisitSituation` and `NpcParty` (does `Exit` remove the entry at once, does it touch Sims of the household). No decompiled `.cs` with `VisitSituation` was found under the main checkout's `game-copy`. Settle this before writing the command; do not guess the call.

**Order for the next agent:** EA exit path; `situation_clear` with a pure, selftested scope decision (a whole situation is refused if any Sim is not an NPC); EA 1.69 agent build and registration; the three `repros.json` entries with `regexCases`; the queue; dry run; selftest-all. Keep the fixes and asi pins of the queue easy to repin: `bugfix/clouding-recloud-slot-1219` is owned by another agent and supplies the next EA build.

## far-away: repro written, NOT RUN (branch `test/clouding-gap-faraway-1219`)

- **No ts3fixes change and no `situation_clear` needed.** The existing op `recloud:<A>,<B>,...` tries the next home after a refusal [verified: `RcOutList`, `RecloudCore.NextCandidate`], so `farnpc` is not used.
- `far-away-sv` now has six `recloud:` steps over six Sunset Valley homes after the clock step. Each step starts at another home: an "in flight" answer ends a step without trying the next home.
- Gate: after `away-arm` moves the camera, `takes + claims` must reach 3 within 60 s, else `FAIL: hollow repro`. `FnrAwayCount` leaves out player Sims.
- Queue: `tools/harness/queues/clouding-gap-faraway-1219.json` (rc1219d fold builds, no `gateWaived`). Selftest: `tools/selftest/farawayhomes/run.ts`.
- [inferred] The six lot ids come from the 2026-12-19 run log and from docs. That each one is an occupied home in this world, and that clouding three of them leaves three NPCs away, is not proven until a run. A wrong id is refused and the next one tried.
- If the run is HOLLOW: read the `recloud candidate` lines for the refusal reasons, then replace the refused homes.
