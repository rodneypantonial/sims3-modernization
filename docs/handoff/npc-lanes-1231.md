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
All 150 killed, 0 survived: 33 on 6e51f7b794 (taken as 0-32, log not reread), 33-149 on this branch.
`node tools/selftest/unloaddesim/run.ts --mutate --range=a-b` (0-based, both ends included) runs a part; a bad range exits 2.

## Seen, not changed
- A trip save that loses only NPC bodies: `CloudedSaveBarrier.cs` calls `DsRefuse`, which writes two log lines. The notices in it are for
  a list fault, a gone town and household Sims, so the player is not told, and no copy is made on this path.
- The tied-NPC change of the routes lane is live by default through `cloudedrecloudnpccancel` (ON).

## Results of the joined head
- ts3fixes compiles against `assemblies-ea169` (c09f023cf3221414) and `assemblies`, taken as Steam 1.67 (8a1b8fb73a066fb1). Not registered.
- rc 0: recloud (with its mutants), recloudtrigger, frozenpageout, petsettle, marine, unloaddesim, cloudedalarmcarry, cloudedcensusflags,
  keepkinds, recloudstampwalk, othersims-mover, cloudedidentity, householdexempt.
- householdexempt first failed on three unlisted sites (one from the gap detach work, two from sharks). All three keep household Sims out;
  they were read and listed in `sites.json`, then the run passed.
- Logs: `C:\ts3wt\_selftest-logs\npcl-*.log`.

## Left
- Mutants of the lane suites on the joined head, ts3agent compile for both games (sharks added a handler), selftest-all, gate-check.
- `petsettle` is not listed in `tools/selftest-pure.txt` or `selftest-all.ts`: check whether selftest-all finds it.
- Register the builds, PLAN.md and docs/index.md lines, game tests. The new switches stay off until those pass.

## Save copy for a far NPC body lost at the write (review F4, 2027-01-01)
923d0105b0 copied the old save whenever any body was watched. Replaced: `DsWriteLinked` (`DesimSave.cs`) puts watched links back,
then checks them right before EA's write, and copies only when one is still missing. Nothing yields between the check and the write,
and EA's write is synchronous (`savewrite.cpp`), while the late Dispose needs a script tick (`DesimSave.cs`, `DsHasSim` comment).
By reading, not seen in game.
- This copy has no rename aside fallback: a failed copy writes on and the notice says no copy could be made.
- "One more try" is the relink only. A full remake waits for frames, which would put a gap between check and write.
- A check after the write stays, for a case not expected: notice without any word about a copy.
- Unchanged: kept names and Sims known lost before the write still copy, with the rename aside fallback.

Checks: savebarrier, directsave, unloaddesim, saveguard, householdexempt, saveaudit, clearnpc rc 0
(`C:\ts3wt\_selftest-logs\npcl6-*.log`); ts3fixes compiles against `assemblies` and `assemblies-ea169`. No game run.
