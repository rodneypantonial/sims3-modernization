# Handoff: savematrix-slot-1219 (triage of save-matrix-recloud-slot-rerun1-1219)

Base: dev bugfix/gap2-faraway-1219 @c61fd8150. Run data: C:\ts3wt\clouding-gap2-rerun-1219\probe-out\queue\save-matrix-recloud-slot-rerun1-1219-2026-12-19-*
(build 89e78070b, ver 0.36.370-rc1219n). Agent stopped at the context cap; no code changed yet.

## Save damage: none seen
- sv-travel-in-recloud-slot: `save_lot same=yes objects=82 of 82 more=0` (Repro-SaveLotTest vs ref); travel save-report
  `kind=travel save carried=0 pagedin=0 sims=64>64 r=0`. No save errors in the three jobs read.

## 1. bp-savematrix-recloud-slot: harness bug, fixed already on the base
- `15:41:17 FAIL: hollow repro: recloud-first: re-cloud not begun: recloud: REFUSED busy with recloud:0xF5900033BA9E8C60`
- Holder = the game's own release re-cloud of Marina Field (WeatherStone lot), ts3native.log 1703
  `recloud begun recloud:0xF5900033BA9E8C60`, retried after `recloud frozen user-cancel ... sim=Aria Trill scope=npc` (1740-1746).
- save-matrix.ts `recloudFirst` (line 80) calls `recloudFree` (recloud-free.ts); cd370dddf ("recloud_free waits out a busy
  re-cloud slot") is NOT in 89e78070b but IS in the base. So the rerun on the base harness waits for the slot (maxS 120).
- Open: whether 120 s suffices while the Marina Field re-cloud keeps retrying; consider maxS 180 like destroy-gate.

## 2. sv-travel-in-recloud-slot: hollow repro (the quithold did not hold the drop)
- Want `recloud: sliced lot=0x6C11001CBF267060 .* flushed-by=travel`, 0 lines.
- ts3native.log 3423-3433: `recloud: slicing lot=0x6C11001CBF267060 objects=89` then `recloud: sliced ... ticks=3 total-ms=132.6 ...
  budget-ms=5` (no flushed-by): the drop ended on its own before the travel. Frozen path: `recloud: frozen own-note ... slices=1`
  (3428), `frozen done ... step=drop` (3437).
- Yet the repro's poll read `recloud: quitstate lot=0x6C11001CBF267060 at=40 hold=1` at 16:04:43. Hold gate is
  CloudedRecloud.cs:2786 `if (sRcQuitHold && s.Next >= 1) return;` in RcSliceStep. Suspect: a frozen (FPO) drop or another
  path ends the slice without RcSliceStep (check FpoDropGate / FpoFDrive / RcSliceFlush callers for one that ignores
  sRcQuitHold), or the quitstate value was read off a stale sRcSlice. Not proven: next agent reads CloudedRecloud.cs near
  1882-1960 and 2760-2800 and the FPO drop code.
- Classification pending the above: hollow repro if the harness can force it; our bug if a non-quit path bypasses the hold.

## 3. sv-save-epvenue-pending-slot: hollow repro (not analysed past the step error)
- `16:09:22 step page_files {"op":"mark","world":"SunsetValley","lot":"0x7D6F001A00D62480"}: ERROR page_files: 0 game folders
  under SunsetValley hold a new page of 7d6f001a00d62480 (want 1)`: the ep-venue re-cloud of Central Park never wrote a page,
  so the `cloudedborn: ep-venue recloud lot=0x7D6F001A00D62480 ...` events never fired. Next: grep its ts3native.log
  (...-sv-save-epvenue-pending-slot-1606-ts3native.log) for `0x7D6F001A00D62480` and `REFUSED busy` (same slot contention?).

## Still to do (brief from the orchestrator)
Fix on this branch, rerun queue tools/harness/queues/save-matrix-recloud-slot-rerun2-1219.json (3 failed jobs) on package
gap2-rerun2-1219-ea169 unless mod code changes (then a new EA 1.69 build, builds.json row naming this lane), fix-ledger rows,
docs/405 pre-mortem + static review, regexCases, dry run exit 0; no selftest-all here (handoff: selftest-all --base 75a37317a,
gate, chain --after gap2-faraway-1219, autoshare, PR #3 verdict); push to dev bugfix/savematrix-slot-1219.
