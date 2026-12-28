# Handoff: recloud-marker-last-1228 (WIP)

Branch `bugfix/recloud-marker-last-1228` from 5b99ca8cb. Not pushed, nothing run in game, no gate, no selftest-all.

Done: switch `cloudedrecloudmarkerlast` (ON), purge moved to `RecloudCore.PurgeLists` with offline test, mutants and a wiring check (try/catch), docs/12387 section (mid-drop answers, pre-mortem, static review), index line.

Left:
1. Log `vis` at page-out too: the `festival-out` line (CloudedFestivalLots.cs:162) has none, only `festival-in` (:230). Add `FlVisibility(ms[0], s.Season)` there, else "vis equal before/after" cannot be read.
2. Register EA + Steam builds (tools/builds.ts, with `commit`).
3. EA queue + dry-run + test-audit. Template: repro `recloud-commit-slice-sv` and queue `recloud-commit-slice-1228-ea.json` on `feature/recloud-commit-slice-1228` (2 commits past our base: d4b1cc7be, 8cb545ffc; not on this branch), lot 0x7D6F001A00D62480. Require `recloud: marker destroy`, forbid ms over 50, `census=equal`, `left=0`, switch in `settings on`. iniBase game-copy/ts3native.ini.copyfirst1227-ea169-eacrash. Check that lot has a marker (festival lot); if not, use repro `clouded-festival-sv`.
4. PLAN.md, fix-ledger row.
