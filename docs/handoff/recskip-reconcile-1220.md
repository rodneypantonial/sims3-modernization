# recskip-reconcile-1220 handoff (WIP, code written, not yet built or gated)

Branch `feature/recskip-reconcile-1220` on `dev/bugfix/recskip-census-1220` @c05cc8b914 (contains recloud-slot-cand-1219, savematrix-slot2-1219). Design: `docs/handoff/clouding-save-root-cause-1220.md` section 6.1. RecordSkip stays default OFF.

## Written (items 1-5)
- `clouded-recskip.inl`: `RkParseTagged` (+ `closed` flag, line `k 1`), `RkReconcileLot` (once per lot, needs the vanilla-dead list, adds orphans to `g_rkOut`, logs `recskip: orphan lot= obj=`), `RkDeadScan` (vanilla load only), `RkShortLot`, row state bit 1 (live at reconcile or paged in), `RkBefore` skips only with `g_rkClosed`.
- `clouded-recskip-ops.inl`: dead file `recskip\<key>.dead.txt`; Pick ops 8 dead scan, 9 write dead file, 10 reconcile lot, 11 closed, 12 save check (reconcile, page in, judge; returns short lots), 13/14 short lot lo/hi; Stat 8 orphans, 9 save_short; `RkSaveCheckAll` logs `recskip: save-short lot= missing= first=` and `recskip: save-check ... recskip_save_short=N`; `RkSavePost` (from `ClSavePost`) logs `recskip: save-short-post`. A pick file without `k 1` skips nothing (`recskip pick-unclosed`).
- Managed: `CloudedRecSkip.cs` `RsSaveCheck` (short lot -> `SgNoScript`, so a game save is refused once then written after a copy, a travel save only logs), census reconciles first, `pick` writes dead list + closed, `pickold` = old picker (parents allowed, still closed) as proof arm; `CloudedSaveBarrier.cs` write delegate calls `RsSaveCheck()` before `CslSaveRefuse`.
- `clouded-test.h`: reconcile / dead / short / parse selftest block (mutants: tools/mutate-clouding-native.ts is automatic).

## Open
1. Build (`native/ts3native/build.cmd out-recskip-reconcile-1220`, log `build-rk.log`), fix compile errors, selftest green. Steam 1.67 = default build.cmd; register `native.recskip-reconcile-1220` in builds.json with sha256 (lineage per docs/1010); ts3fixes package build for managed half.
2. Queue (copy `tools/harness/queues/clouding-recskip-fix-1220.json`): smoke first; arms: `pickold` proof (needs a repro op: repros.json `clouded-recskip-sv` steps call `CloudedRecSkip pick` -> add an arm with `pickold`; expect `recskip: orphan` lines, census equal, `recskip_save_short=0`); never-allowed lines `recskip: orphan` (new picker arm), `recskip_save_short=[1-9]`, `recskip: save-short`; reload without the mod (S4 step missing, docs/370); negative play-delete after reconcile (no save-short, stays gone). Arm with `TS3_PROPAGATE=0 --after meteor-lot-rerun2-1220`, `gateBranch`, dry-run, regexCases. No `chain.ts stop`.
3. Per-state saves (design 6.5 item 4) = second queue.
4. Docs: docs/index line, PLAN.md, fix ledger, doc number via tools/registry.ts; docs/51 inference rows. Gate: `node <main>/tools/harness/gate-check.ts --branch feature/recskip-reconcile-1220`; `node tools/selftest-all.ts`.
5. Pre-mortem: reconcile before first settled census can resurrect a play-deleted record (play before first managed census, page-in or save); no dead file (no measuring-load pick) = nothing judged (`save-unchecked`); dead cap 16384 rows; the pick list is the only lot source for the save check (a lot reconciled via census is covered too).

## Status at stop
Native build compiles (out dir native/ts3native/out-recskip-reconcile-1220, asi built 07:55); selftest.exe was still running its tail when context ended; "clouded: PASS" printed, including the new reconcile block. Check build-rk.log (untracked) for the final exit, then continue at Open 1.
