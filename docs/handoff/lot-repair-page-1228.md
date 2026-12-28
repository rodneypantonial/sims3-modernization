# Handoff: lot repair from an older page (step 6a, 2026-12-28)

Branch `feature/lot-repair-page-1228` from 573ab5d52. WIP: native part only, NOT built, NOT tested.

## Done
- Native hunk of 5995ee896 applied; Mark op 20 is now 26. A load from an older page never clears the bad mark
  (`!p.swapGen` at ClBadProve), so the damaged page is never pruned. `TestClSource` came with the hunk.
- Reserved `fixes-9998` (counter: lots repaired; record of op 26). `kCounterSlots` still has to cover 9999.
- `native/ts3native/clouded.cpp.rej` (untracked, not committed): only the ClQuitImpl hunk, applied by hand. Ignore it.

## Coordinator change 2026-12-28
- No `.keep` entry point: a `.keep` holds only the .sims3, not page files. Another lane
  (`feature/lot-page-copy-1228`) adds a second page copy that native page-in tries before marking bad. This repair is
  the fallback after it. Keep the clouded.cpp part small so both merge.

## Older page after prune (read in code, ClPruneRun / ClPageKept)
A page stays if the live set or any born manifest names that lot + generation; manifests are never pruned; a bad-marked
lot keeps all pages. So an older page exists when the lot was re-clouded at least twice with a save after an earlier
re-cloud. First re-cloud only, or re-clouds never saved: no older page. Frequency in real saves not measured.

## Managed design (not written)
- Switch `[Tunable] Instantiator.kCloudedLotRepair = true`.
- `SgPageInEnd`: rc -4 adds the lot to a repair set (cleared in `SgShortReset`). One try per lot per session.
- `CbScan`, only when not `sSaveBarrier`: skip with a notice if `RkHouseholdLot(lot, Household.ActiveHousehold)`,
  `RkExemptSimOn(lot)`, lot == null (household / selected / unknown: not auto-repaired, pages and mark kept) or
  `CiUrnsHeld(id)` (held urns may be missing from the older page; they stay held and live). Else `CbPageIn(id, "repair")`.
- In `CbPageIn`, right before `CloudedIc.PageIn`: `CloudedIc.Mark(26, lo, hi, 1 /*older*/, 1 /*use*/, 0, 0)` for the
  lot being repaired (any page-in drops the switch, so set it nowhere earlier). 4 = switched; <0 = no usable older page.
  `CbClearEnsure`'s second load (rc -7) is not switched.
- Census exception: a repaired lot returns early from `SgLoaded` (before `sRcLots` census) and goes to `SgNotJudged`
  in `SgJudge` (never `SgMarkBad(false)`).
- Notices through `SgNotice`, text and gate pure in `CloudedSaveGuardCore`, with mutants: repaired / no older page.
- "Copy first": pages are immutable and the damaged one stays; no extra file copy planned.

## Still to do
Managed part, saveguard tests and mutants, native build + selftest, docs/1062 design with pre-mortem and static review,
docs/index.md, PLAN.md, fix-ledger.jsonl, builds.json row, repros above the sweep-* block, queues for Steam 1.67 and
EA 1.69 (damage step: see `test/damaged-page-repro-1228`).
