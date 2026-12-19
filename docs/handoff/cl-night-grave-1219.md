# cl-night graveyard + slot-bug triage (2026-12-19, branch bugfix/cl-night-grave-1219, base preview-src/clouding-1219 fcca667a72)

## Graveyard
- [verified in code] CloudedRecloud.cs RcObjectsRefusal: `g is IUrnstone && !CiOn()` is the urnstone pin. CiOn = cloudedborn shortcut + kCloudedStableIds. rc1219d has kCloudedStableIds ON (every sweep job requires it), so an urnstone is NOT a refusal there; a graveyard lot can re-cloud (docs/370 sec 65.9 holds the dead Sim's description). Only `pinned: rabbit hole` (and the transient/other guards) can still refuse it.
- [verified] "never born" (docs/370 / 12-05 scan, born_all_levers n) is a rule-table fact from before kCloudedBornUrns (sec 71): forceVenues pages in the graveyards not clouded at start.
- [not seen] No finished job ever re-clouded a graveyard (no `kGraveyard swept` / `forceVenues kGraveyard` line in probe-out/queue). Whether it passes is open.
- Fix (harness only): `args.refusedOk: ["kGraveyard"]` (set in the 7 clouded-sweep-*-gap repros). In sweep-venues.ts a required venue whose lots are ALL refused by `pinned: urnstone|rabbit hole` (sweep SKIP "re-cloud refused (by design)") is not HOLLOW; it prints its own line `sweep venue-refused kGraveyard: N lot(s) refused by design ..., 0 swept, lots untouched; NOT counted as swept`. Any other refusal reason, any FAIL row, or no row at all stays HOLLOW; PASS rows count as swept as before. clouded-sweep.ts: a by-design refusal whose lot still logs `recloud out lot=0x<hex>` after the ask is a FAIL (lot must stay correct).

## Slot bug
- Branch dev/bugfix/clouding-recloud-slot-1219 @7c7d899711 (docs/handoff/clouding-recloud-slot-1219.md): not built, not gated (gate exit 2, save matrix queue not run, merge conflicts with redemptor/clouding-1217-tests expected). Save-path adjacent: not switched in for tonight.
- rc1219d kept. Known-bug signature: every queue now forbids `^ts3fixes: cloudedborn: ep-venue recloud lot=0x[0-9A-F]{16} stays in: answer lost to ` (0 lines) with regexCases; the queue note says a FAIL on it IS the slot bug.

## Worlds skipped for an equivalent result
None of hs, mh, rh, st, mv, lp has a result on rc1219d (docs/handoff/clouding-gaps-c-1219.md: ss covered, rv/su/tb Lenovo's). Nothing skipped.

## Chains
chain.ts starts `queue.ts <queue>` at run time with cwd = the queue's worktree (C:/ts3wt/preview-clouding-1219), so the corrected queue files, repros.json, clouded-sweep.ts and sweep-venues.ts were copied into that worktree (uncommitted there). No chain was stopped.
