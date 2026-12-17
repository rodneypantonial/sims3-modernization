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

## Next agent: start here
1. Reserve counters/versions via `ts3-agent-merge` skill before building.
2. Verify the bug-1 hypothesis statically, then fix + selftest + mutants.
3. Bugs 2 and 3, R12 check (`git branch -a --list '*redemptor*'`), queues, builds.json, PLAN line, gate-check, push to dev.
