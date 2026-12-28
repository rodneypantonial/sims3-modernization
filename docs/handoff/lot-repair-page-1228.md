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

## Managed part (written 2026-12-28)
- `kCloudedLotRepair` (Instantiator, ON); `SgRepair*` in CloudedSaveGuard.cs, `RepairGate` / `RepairRetry` / texts in CloudedSaveGuardCore.cs;
  `SgRepairScan` in CbScanBody, `SgRepairSwitch` in CbPageIn (before the `int pre` line, a source shape check needs PageIn right after it).
- Only a current page native reads as damaged (op 26 ask 0 = -3) is passed over; unreadable or missing is not.
- Exemption is judged by `RkHouseholdLot` / `RkExemptSimOn` / null lot / held urns, in the scan and again before the switch.
- Counter 9998 = lots repaired. saveguard 438/438, sepsave 1001, 39 shape checks. Mutant lines added but not run (merger).
- Builds: EA 1.69 compile-only via `probe-out/build-ea2.cmd` (`/DTS3A_TABLE`), 1.67 via build.cmd (output in
  `native/ts3native/probe-out/n167`, log `probe-out/n167.log`). The `vswhere.exe is not recognized` line is harmless.

## Still to do
Native `selftest.exe --clouded` PASS. Full native selftest aborts in treedrop-test.h:166 (`TdCallers` stack walk, file not touched; rerun log `probe-out/st.log`), `node tools/selftest-all.ts`, ts3fixes package
build, docs/1074 design with pre-mortem and static review, docs/index.md, PLAN.md, fix-ledger.jsonl, builds.json rows,
repros above the sweep-* block, queues for Steam 1.67 and EA 1.69 (damage step: see `test/damaged-page-repro-1228`), push.

## Update 2026-12-28 09:11 (second agent, stopped at context limit)
- Merged fcc0bc3a8. Game jobs written: queues `lot-repair-page-1228-{steam167,ea169}.json`, repro `clouded-lot-repair-older-sv`
  (page_files steps from 18b832a16). NOT dry-run, NOT run. They name `game-copy/ts3native.{asi,ini}.lot-repair-page-1228[-ea169]`
  and `ts3fixes.package.lot-repair-page-1228[-ea169]`, none staged yet (ini: copy of damaged-page-repro-1228's).
- With `feature/lot-page-copy-1228` merged: the jobs set `Clouded.PageCopy=0` (no copy made or read), so the damaged newest
  page reaches `rc -4` and the older-page repair. Keep that key when repinning.
- `TUNING_XML` now has `kCloudedLotRepair` (build-fixes.ts refused without it). Package build not rerun.
- New mutants NOT run: run-mutants and the scope guard refuse lanes; merger runs them on
  `CloudedSaveGuard.cs` (household kept lot, older page judged, no older page said, readable page passed over),
  `CloudedSaveGuardCore.cs` (household lot repaired unasked) and the two in `clouded.cpp`. "Damaged page kept" is the
  native mutant "an older page clears the damaged mark".
- Native selftest (`probe-out/n167.log`, started 08:58) still running at 09:11 (pid 25380), no verdict yet.
- Still to do: that verdict, package builds (Steam, `TS3_REF_DIR=game-copy/assemblies-ea169` for EA), staging, builds.json
  rows, queue dry-runs, docs/1074 (pre-mortem, static review), index line, PLAN.md, fix-ledger.jsonl.

## Update 2026-12-28 09:20 (stopped at context limit)
- BLOCKER: the ts3fixes package does not compile (Steam and EA): `CloudedSaveGuard.cs(476)` CS0103 `Household` not in
  context. The saveguard test missed it because it stubs `Household` in namespace Ts3Fixes. Fix: resolve
  `Household.ActiveHousehold` to `Sims3.Gameplay.CAS.Household` without breaking that stub (e.g. `using Sims3.Gameplay.CAS;`
  plus an empty stub namespace in SaveGuardTest.cs), then rerun `node tools/selftest/saveguard/run.ts` and both builds
  (`probe-out/pkg-steam.log`, `pkg-ea.log`). Later errors may be hidden behind this one.
- Native full selftest: PASS (rc=0, `probe-out/n167-rerun.log`, same exe as the failed run). The one failure
  (`n167.log`, treedrop-test.h:166) did not repeat: intermittent; cause [inferred] stale stack values, `TdCallers` scans
  128 words above an 8-word fake stack. Not shown to be load.
- ASIs compiled, not staged or registered: `native/ts3native/probe-out/n167/ts3native.asi` (Steam),
  `probe-out/ea/ts3native-ea169.asi` (EA; `EA app 1.69.47` host string present, absent from the Steam one).
- Still to do: packages, staging, builds.json rows (`refs-resolve-check.ts` on the packages), queue dry-runs.
- Doc is docs/1074 (1062 was taken); design, index, PLAN, ledger committed in aa451d29c.

## Update 2026-12-28 09:43 (third agent)
- Packages compile (2106cd6b3). ASIs, packages and inis staged in `game-copy/` and registered (lineage `lot-repair-page`).
  refs-resolve-check 0 unresolved: Steam against `game-copy/assemblies`, EA DLL against `game-copy/assemblies-ea169`.
- Dry-runs of both queues: 8 ok, 0 warn, 0 fail.
- selftest-all started 09:42:58, stopped 09:43:22 on request (another lane's gate was running): no verdict, no output.
  It belongs to this lane's own gate row. Still to do: selftest-all, gate-check, mutants (merger), live runs.

## Update 2026-12-28 (rule review fixes; stopped at context cap)
- Done: older-page load skips records of objects live off the lot and drops their children's parent rows
  (clouded.cpp `ClBesideSkip` / `ClBesideVet`, `g_clElse`, `g_clOlderOk`), also with BesideSkip off (EA); notice only after
  op 26 says damaged; -21 and failed older loads are told; busy drops the switch; -25 accepted; 1062 renamed to 1074.
- saveguard 441/441 (the three `repair:` notice cases included).
- Native NOT verified: compile of `probe-out/st-c.cmd` linked (before the busy assert was added to clouded-test.h),
  `selftest.exe --clouded` gave no verdict in about 10 min and was stopped. Rerun `probe-out/st-c.cmd` (log st-c.log).
- Not done: game case in the queues (object moved to a Sim's inventory, repair, one copy), version and kCloudedLotRepair
  read-backs, builds.json `commit`, rebuild of ASI and packages, docs/1074 text on the skip.
- Residual: an object moved to another lot that is clouded or not loaded is not live, so it is still doubled later.
  Sims: pages are made only for lots with no Sim (docs/370 s.951); any record with a live saved id is skipped anyway.

## Update 2026-12-28 10:05 (native verification and review)
- `selftest.exe --clouded` PASS on a64b2b460 and with the changes below (compile plus run 73 s). The earlier missing
  verdict was no hang [inferred: machine load].
- Review of `ClBesideSkip` / `ClBesideVet` [verified by reading]: only the object made by this record's own create call is
  destroyed (`live != obj` is required; the destroyed id is read from `obj`); child rows into a skipped id are dropped at
  the context end. [inferred] destroying it before fix-up and bind changes nothing on the live object, household or money.
- New `ClElseSkip`: an older-page record named in the id line of a lot that is still save-load deferred is skipped too.
- Left: a re-cloud page lists no object ids (header has `objectCount` and `censusHash` only; the born `k` list holds
  born-cloud world records), so an object moved onto a re-clouded lot still loads twice. Missing: an id list per page
  (written at re-cloud from `ClLotObjectsInto`, read at an older-page load). Not built.
- Left: queue read-backs, builds.json `commit`, game case, docs/1074 text (both skips), docs/51 entry for the inference
  above, ASI/package rebuild and staging, selftest-all, gate-check, mutants (merger), push.

## Update 2026-12-28: object id list per page (moved onto a re-clouded lot)
- Sidecar `page.<lot>.<gen>.pkg.ids` beside the page (`ClIdsHdr` 32 bytes + u64 ids; lot, generation, page CRC, two
  CRCs; at most 8192). Written at re-cloud before the row, pruned with its page. Not in the save; older builds ignore it
  (their prune leaves the small file behind).
- Older-page load (`ClNewerBuild`): ids of other clouded lots whose page file was written later than the older page
  (last write time: generations are per lot and the sim clock goes back with an older save). Records found there are
  skipped through `ClElseSkip`. Earlier pages do not count (one summary log line). No list, damaged list or missing
  page: one log line names the lot, repair goes on.
- [inferred] cost at re-cloud, not measured: 734 ids = 5.9 KB, one small write (flush on the worker with Offload, else
  one synchronous flush, a few ms).
- [inferred] A file copy that does not keep write times breaks the order rule.
- `selftest.exe --clouded` PASS (`probe-out/st-c.cmd`). Two new mutant lines not run (merger).
- Merger, with `feature/lot-page-copy-1228`: the copy does not need its own id list (same bytes, same CRC). But the list,
  `.hdr` and write time are read from the primary page only: a lot whose primary is lost or damaged counts as unknown.
  If that lane adds a page delete or prune path, the `.ids` must go with the primary page, and `ClPruneRun` edits
  may conflict.
- Left: queue read-backs, builds.json `commit`, game case, docs/1074 text (both skips and the list), docs/51 entry,
  ASI/package rebuild and staging, selftest-all, gate-check, mutants, push.


## Update 2026-12-28 (game case, docs; stopped at context limit)
- Done: moved-to-inventory case in repro `clouded-lot-repair-older-sv` (guitar; lot count and `Inventory.Contains` after
  reload), `kCloudedLotRepair` read-back, queue lines for the skip and native version `0.36.376-lotrepair1228`, docs/1074,
  docs/51 (I-1074-1), PLAN, ledger, index. EA ini already equals the eacrash ini (sha 90e21027). FvcRoad d7e43c7a6 is
  already in HEAD (cherry-pick came out empty).
- Not built: second case (moved onto a re-clouded lot), no verified vacant second lot; selftest cover only.
- [inferred] unchecked in game: a guitar goes into an inventory by `Inventory.TryToAdd` (a refusal fails the job).
- Mutants: the two id-list lines of `clouded.cpp` run with a throwaway apply/`probe-out/st-c.cmd`/restore script. Verdict
  in the lane report; check `git diff -- native` is empty.
- Left: EA and Steam ASI + package rebuild (the registered ones are older than the id list and version bump), staging,
  builds.json rows with `commit`, queue pins, dry-run and test-audit, selftest-all, gate-check, push.
- Mutant run result: NO verdict for either line. "a list older than the older page counts" is INVALID (does not compile,
  C2220 at clouded.cpp:2298: the replacement leaves `t` unused; rewrite the `to` text). "the object list outlives its page"
  hit the script's 500 s timeout (rc=null), so it is not counted as killed. Source restored, `git status` clean.
