# npc-lanes-1231: NPC hold, sharks and NPC routes in one branch

Branch `merge/npc-lanes-1231`, worktree `C:\ts3wt\npc-lanes-1231`, from 21d8ff0249. Merged in order: 6e51f7b794, 7c86909194, f6ca9fc806.
Nothing has run in the game.

## Conflicts (all in the routes merge)
- `CloudedRecloud.cs`, gap detach: the routes version is kept (`RcSliceTimers` captures and holds the timers before the gap). The
  NPC hold lane's own hold and release for the gap are dropped: with both, the release would have undone the hold taken before the gap.
- `CloudedRecloudTrigger.cs`, `RtMovers`: both new fields (`Pass`, `Rx`).
- `build-fixes.ts`: both tuning entries, both False.
- Source checks (`recloud`, `recloudtrigger`, `frozenpageout`): routes' gap checks, plus both lanes' patterns in the shared lines.

## Mutants of unloaddesim
`--range=a-b` (0-based, both ends included) runs a part of the 150; a bad range exits 2. 33 were killed on 6e51f7b794 (taken as 0-32),
33 on this branch. The rest, one at a time from the worktree root, for each of 34-62, 63-91, 92-120, 121-149:

    node tools/selftest/unloaddesim/run.ts --mutate --range=34-62

Results: `C:\ts3wt\_selftest-logs\npcl-mutants.txt` (one line per slice), logs `npcl-unloaddesim-mut-<range>.log` beside it.

## Seen, not changed
- A trip save that loses only NPC bodies: `CloudedSaveBarrier.cs` calls `DsRefuse`, which writes two log lines. The notices in it are for
  a list fault, a gone town and household Sims, so the player is not told, and no copy is made on this path.
- The tied-NPC change of the routes lane is live by default through `cloudedrecloudnpccancel` (ON).

## Results of the joined head
Suites: `C:\ts3wt\_selftest-logs\npcl-suites.txt`, builds: `npcl-builds.txt` (both written while the runs go; logs `npcl-*.log`).

## Left
- Mutants of the lane suites on the joined head, ts3agent compile for both games (sharks added a handler), selftest-all, gate-check.
- `petsettle` is not listed in `tools/selftest-pure.txt` or `selftest-all.ts`: check whether selftest-all finds it.
- Register the builds, PLAN.md and docs/index.md lines, game tests. The new switches stay off until those pass.
