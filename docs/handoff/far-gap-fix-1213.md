# Far gap fix 1213 (G1 placeholder paged out, G2 save with no active household)

Branch `bugfix/far-gap-fix-1213` from dev `feature/far-sim-1212d` @bff4049bf. Findings: `docs/handoff/far-gap-hunt-1213.md`
(branch `docs/far-gap-hunt-1213`). Work in progress; nothing built or run yet at this commit.

## Done
- G2 rule `UnloadDesimCore.SaveScope` and its use in `DesimSave.cs` (`DsPlayer`: `DsDecide`, the fade-in-flight loop, the drain
  test). Counter 9363 (`fixes-9363`), log tail `no-active-household=1`.
- G1 rules `UnloadDesimCore.PlaceholderOnUnload` / `PlaceholderOrphan` (not wired yet).

## Left
- G1 wiring: `Ft4UnloadLot` from `ClearArea`, `Ft4Orphans` from `CbFinish` and `UdReinstate`, counters 5558 / 5559.
- Tests and mutants in `tools/selftest/unloaddesim`, C# build, docs/51 §849 (reserved `ledger-849`), registry row 5540-5559.

## Next commands
- `node tools/selftest/unloaddesim/run.ts` then `--mutate`
- `node tools/setup/build-fixes.ts` (single C# build)
