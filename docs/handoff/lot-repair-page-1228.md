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
