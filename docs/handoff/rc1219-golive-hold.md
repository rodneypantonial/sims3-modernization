# Handoff: RC lane B, rc1219-golive-hold (2026-12-17)

Branch `bugfix/rc1219-golive-hold` from `dev/integration/clouding-1216-main` (a13e7c886f, ts3native 0.36.368-cm1216).
Worktree `.claude/worktrees/rc1219-golive-hold`. Stopped early: context hook hit the cap during the first read pass.
Nothing built, no code changed, no counters reserved yet, no game runs, no background processes alive.

## Task (from the orchestrator)
1. Bridgeport `bp` / `bp-far-search-clouded`: `picker_play` never goes live in 300 s after the `hold` step answered
   `cloudedborn: hold left 21`, household Angelista into Floodgate Apartments (ours int1212e-night, Dalexlol 12-13 and 12-16).
   Our int1212e bp-far-search-clouded also has a `reflect_call` answer mismatch.
2. Starlight Shores `ss` (Dalexlol 12-16): `picker_play` into Villa De Grande stuck behind modal `Dialog: Loading... `
   (`active_household` set, `live` false).
3. `VnRunGate` on `InteractionInstance.RunInteractionWithoutCleanup` (a yielding frame): safe and correct? Answer statically, fix if wrong.
Deliver fixes behind existing switches (ON), selftests + mutants, builds.json `<kind>.rc1219-golive-hold-1217`, docs + PLAN line,
queue files `rc1219-B-bp`, `rc1219-B-bpfar`, `rc1219-B-ss` (version read-back regex + regexCases + est. minutes). Push to dev, no merge.
Also check Redemptor's untested venue-gate change R12 on dev `redemptor/*` branches.

## Evidence gathered (public #1084 comments, data only)
- 12-16 20:00 Dalexlol: both BP jobs stop on the job's SECOND load: `hold` -> `hold left 21`, then `picker_play` (Angelista into
  Floodgate Apartments) never live. ts3native.log: `play: still waiting after 60000 ms, live False, active none; Jacquelin Chamberlin [none]
  Lotta Greaves [none] Sinjon Frank [none] Tilman Abbot [none]` (household Sims have no Sim objects). 6 of 6 runs; `bp-far-search`
  without clouding passes. 12-15 shape: `{"active_household":null,"live":false,"sub_state":"PlayFlowState","flow":"PlayFlowInWorldFlow","flow_state":"ChosenState"}`.
- SS 12-16 20:00: `picker_play` into Villa De Grande stuck behind modal `Dialog: Loading... `, `active_household` set, `live` false.
  The 12-13 IP "Loading..." hang (Luxury Villa, `play: lot chosen ... live False, holds 0`) looks like the same family; autopilot
  `ap click: Loading... -> dialog_expect accept_all: (not clicked: no acceptable button: )`.

## Code read so far (CloudedBorn.cs at a13e7c886f)
- `hold` harness op (l.2893) only sets `sCbHold`; it blocks the background fill (l.2717) only. Must-loads (l.2704) run only in Live.
- `CbStep` in PlayFlowState (l.2697): `CbPageAll("play flow", vacantOnly: true)` pages in only rows with the vacant flag (Expect col 3 &2)
  or houseboat units (l.2412). An INHABITED born home (NPC home row, docs/370 §42 unloaddesim / `CloudedCore.VacantRow`,
  `npc-homes ... marked N`) is never paged in while the picker runs.
- `CbHomeGate` / `CloudedHomesCore.MarkGate` (l.738, CloudedHomesCore.cs:18): inhabited homes stay loaded at the mark unless
  the NPC-homes path marks them born.
- Hypothesis [inferred, not verified]: on the second load the save carries Floodgate Apartments as a born NPC home (household Sims
  de-simmed, hence `[none]`); picking it in PlayFlow neither pages it in (vacantOnly) nor runs a must-load (Live only), so EA's
  `PlayFlowInWorldFlow` ChosenState waits forever for Sims that are never instantiated. `hold left 21` is a symptom (21 rows left),
  not the cause. Check next: the household-pick path (`PlayFlowModel` play/choose, PlayTrace.cs l.189-222 `ChosenLot`) and whether
  any hook pages in the chosen household's home before EA instantiates it; the 1216 Dalexlol log lines `npc-homes` and `pagein` for
  Floodgate's lot id; `tools/harness/triage-diff.ts` on our int1212e-night bp jobs. Fix shape if confirmed: page in the chosen
  household's home lot (and its deed lots) synchronously in a pre-hook on the play/choose call, as CloudedHomesCore.PageBefore does
  for arrivals; household rule: this is a page-in, so no exemption question.
- Bug 2 and bug 3 not started. For bug 3: swap-stack-audit.csv l.575 and docs/1016 / docs/1021 describe the stub RunOrig remap;
  question is whether a saved stack holding a `VnRunGate.RunHook` frame resumes correctly after a reload / hook swap.

## Pass 2 (bug 1 only): hypothesis checked statically, fix site found, nothing built
The context hook stopped this pass too; read only this section and the files named here.
- [verified, decompiled PlayFlowModel.cs l.551-1000] `PlayExisting(lotId)` -> `ActivateExisting` -> `MiniLoad.Show(waitForSims: true, lotId, ActivateSimScreenMaskedFunc...)`
  -> `ActivateSimScreenMaskedFuncFromHousehold` -> `BinCommon.ActivateSim` (BinCommon.cs l.946) picks the first member whose
  `CreatedSim != null`. With no Sim objects, the flow has nothing to activate: this matches `active none`, `[none]`, ChosenState.
- [verified] The harness `picker_play` (ts3agent StartPathHandlers.cs l.111, HarnessHandlers.cs l.882) and the player's Play arrow
  both reach `PlayFlowModel.PlayExisting`. Our only hook there is `PlayTrace.cs PlayHooks.PlayExistingHook` (l.229), which only logs.
  Nothing pages in the picked home or makes its Sims before EA's MiniLoad.
- [verified] Why the residents have no Sim on a save load: `CloudedSaveLoad.cs` l.587-593 marks an NPC home from the save
  (`NpcHomeLift`, cloudedsaveloadnpc) WITHOUT the vacant flag (`vac` needs Occupied==kNo), so the play-flow `CbPageAll(vacantOnly)`
  skips it. `UnloadDesim.cs UdReinstate` (l.432) then holds the residents far (`UdRsHoldFar` -> `FarTake.cs UhHoldAtLoad`, sFt4
  record, no placeholder) or queues them for `UdReinstateLaterTick`, which needs `CbLive()`. Ft4 wakes run only live. So in Play Flow
  nothing ever makes them.
- [inferred, docs/51 entry still to write] This is the cause of bug 1. One check is left: confirm the 12-16 Dalexlol ts3native.log
  shows `clouded-desim: far-held-load sim=<Angelista member>` or `desim: reinstate ... far-held=N` for Floodgate's lot. Our
  `node tools/harness/triage-diff.ts int1212e-night --last` returns only the IP sweep row; pass `--job` for the bp job.
- Fix design (build exactly this; not a retry): in `PlayHooks.PlayExistingHook`, before `PlayExistingOrig`, when `CbLive()` and
  `cloudedborn` is on, call a new `Fixes.PlayPickPageIn(lotId)` (new file `CloudedPlayPick.cs`):
  1. if `HlBorn(lotId)`: page the lot in whole and synchronously, as `HlPageSync` does (`CloudedHomesCore.PageBefore` with kHlTries).
     `CbClearEnsure` allows it in Play Flow (`BornHouseholdPageIn`: no active household yet, so hhKnown is true and the lot is not the active household's).
  2. for every `lot.Household.AllSimDescriptions` with `CreatedSim == null` that is not away (`UdAway`): if `sFt4.Has(id)` (or the stub took it), call
     `Ft4Wake(d, <kind>)` (rebuild through `SimDescription.Instantiate`; add a T4 kind "pick" if none fits). If it is on `sUdRsLater`,
     remove it and `UdRsMake(d, home, 1)`.
  3. log one line `cloudedborn: play pick lot=0x.. born=<0|1> paged=<0|1> made=N left=N` (queue regex). `left > 0` is a FAIL line.
  Household rule: this makes the picked household's own Sims exist as in vanilla (page-in and reinstatement, no skip or fake), so no
  exemption question. Put the decision (which members to make) in a pure core function with selftests and mutants.
  Also do the same in `PlayBinHook` only if its lot is born (a bin family moves onto a born lot): `Lot.MoveIn` already pages in via HlPageSync, so probably not needed; check.
- Queues still to write: `rc1219-B-bp`, `rc1219-B-bpfar` (bp / bp-far-search-clouded, two loads, regex on the play-pick line and on `live True`).

## Next agent: start here
1. Reserve counters/versions via `ts3-agent-merge` skill before building.
2. Verify the bug-1 hypothesis statically, then fix + selftest + mutants.
3. Bugs 2 and 3, R12 check (`git branch -a --list '*redemptor*'`), queues, builds.json, PLAN line, gate-check, push to dev.
