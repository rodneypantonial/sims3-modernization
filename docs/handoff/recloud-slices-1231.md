# recloud-slices-1231 handoff (2026-12-31, part 2 stopped at the context cap)

Branch `feature/recloud-slices-1231`, pushed to dev. Not gated, not merged, NOT RUN in game.

## Done
- Statics scan in 5 ms steps (`cloudedrecloudstaticsslice`, on); `TUNING_XML` entry was missing and is added.
- Page set in 5 ms steps with a commit recheck (`cloudedrecloudpageslice`, on); docs/12391, docs/51 sec. 888.
- Both switches in the ts3agent read-back list. docs/index, PLAN, fix ledger rows.
- `tools/selftest/recloud/run.ts`: rc=0, 591 checks, 272 of 272 mutants, 53 wiring sites.
- ts3fixes compiled rc=0 for EA 1.69 and Steam 1.67 before the page set port (statics entry in).

## Left
1. Confirm the compile of the ported tree for both (`tools/setup/build-fixes.ts`, TS3_REF_DIR = main game-copy `assemblies-ea169` / `assemblies`; over 180 s each).
2. Suites, one at a time, in the background: recloudtrigger, frozenpageout, hbsail (its pin was updated, not run), cloudedspawngate.
3. Compile ts3agent (`PatchHandlers.cs` changed).
4. Untracked scratch files `recloud-slices-*` and `build-recloud-slices-*.log` in the worktree root: not committed.
