# 416. In-play re-cloud trigger (2026-12-11, built, NOT RUN)

Branch `feature/clouded-recloud-trigger-1211` (off `feature/far-clouding-1208y-1211` baa2c92e0). Switch `kCloudedRecloudAuto`
(default ON in the clouding line, needs `cloudedrecloud`). Counters 6265-6270 (scans, starts, outs, refused, cooldown waits,
tight starts). Ledger docs/51 §813. Files: `RecloudTriggerCore.cs` (pure), `CloudedRecloudTrigger.cs`, one call in `CbStep`.

## 1. Policy
- Every 10 s real time (not paused, live mode, no save, no re-cloud job / slice / freeze, world not damaged, active household and
  selected Sim known, no harness re-cloud op in the last 120 s) one scan of the loaded lots.
- Skip: `FarLotExempt` (household home, active lot, selected Sim's lot, a household-scope Sim on it, unknown scope), NPC homes
  (until far-Sim takeover, docs/410 S6), clouded or re-clouded lots, unreadable lots.
- Busy (idle clock restarts): held by the preload ring or a page-in check; seen (`UfLotSeen`); within `PreloadCore.OutM`
  (kCldFarM + 120 m = 370 m) of a household-scope Sim or its route end, or within 390 m of the camera target or eye.
- Ready: idle 120 s (the ring's release hold), 30 s when memory is tight (native op 7, `HpTight`, docs/376 §11.8), no cooldown.
- The farthest ready lot goes to the existing job `recloud:<id>`: frozen sliced page-out (docs/399, docs/370 §114) with every
  never-re-cloud rule (RecloudDecide, object refusals, ClearArea de-sim of NPCs). Refused: 10 min cooldown; "(retry)": 30 s.
- Save while pending: the job waits (RecloudCore.StepRuns); docs/370 §67 save-complete pages in changed out lots.
- Harness (test only): `CloudedBornCheck("recloud-auto:off|on|now|status")`.

## 2. Static review
Diff read against §1: every rule maps to one core line, each with a mutant (25 killed, 0 survived). Household-scope Sims are
only anchors; no household Sim is touched by the trigger itself.

## 3. Pre-mortem
- Default ON: existing repros far from the household may see extra re-clouds after 120 s idle (mitigated: any harness re-cloud
  op quiets it 120 s; `recloud-auto:off` for repros that need a fixed world).
- Each refused ask walks Sim references on the sim thread (~0.7 s worst, docs/370 §29): cooldown 10 min bounds it.
- 370 m on small worlds may leave no candidate (no gain, no harm).

## 4. Tests
`node tools/selftest/recloudtrigger/run.ts [--mutate]`. Queues: NOT WRITTEN yet (handoff docs/handoff/recloud-trigger-1211.md).
