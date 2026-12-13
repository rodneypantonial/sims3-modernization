# Handoff: bugfix/cache-audit-fixes-1213

Base: `bugfix/cand-review-1213` 9f6117041. Worktree `.claude/worktrees/cache-fixes-1213`. Nothing was run in the game.
Source of the tasks: docs/handoff/clouding-off-audit-1213.md row A4 and PR #3 comment 7666799662 items 3, 4, 5, 7.

## Done
1. **Weather-stone re-cloud (A4)**: stone parts of `bugfix/stone-recloud-shared-1212` (ea45ada9f) taken three-way; docs/370 §215.2 to §215.9, ledger §858.
   Switches (already on in the base): `kCloudedKeepWeatherStone`, `kCloudedRecloudKeep`, native `[Clouded] RecloudKeep=1`.
   Changes against the branch: the household-reference lift passes the live stone only (`RkStoneOnly`), `StoneReset` drops a cut-off op,
   new detection line `stonercl: ERROR <n> weather stones after the page-in`.
   Proven offline: `node tools/selftest/keepkinds/run.ts` (does not compile on the base: fails before), `cloudinggates`, `householdexempt`,
   `cloudedhousehold`, `recloud`, `frozenpageout`, `cloudedalarmcarry`, each alone. ts3fixes compiles against EA 1.69 and Steam 1.67 assemblies.
   Inferred, needs the first run: the native page-in twins the kept stone's record (no second stone); see ledger §858.

## Left
- `selftest-all` was NOT run (the heavy slot belongs to the release and the fold tonight). Run it before the fold.
- ts3agent (`ControlHandlers.cs`: `move_object near` a lot uses the lot centre, answer names the lot) was not compiled here.
- No build is registered in builds.json: the fold builds the set.
- Queue draft `docs/handoff/cache-audit-fixes-1213-stone-queue.draft.json`: placeholders for the pinned files, steps inline, no save, no reload,
  no travel. Turn it into a real queue (repros.json entry before the sweep-* block) once the set has a green gate; the save and reload
  half of the branch's repro `stone-recloud` comes after that.

## Next commands
- `node tools/selftest/keepkinds/run.ts`
- `TS3_REF_DIR=<main>/game-copy/assemblies-ea169 node tools/setup/build-fixes.ts` and the same with `incoming-steam167/x/assemblies-steam167`
- `node tools/selftest-all.ts` when the machine is free

## Task 2 (comment item 3), done
`CbStoneSpawn` skips a drawn lot whose page-in failed (`CloudedCore.StoneSpawnLotOk`), and `SpawnHook` makes no stone at all, ours or EA's,
while the pinned stone lot is still out after the settle (`CloudedCore.StoneSpawnHold`): that lot holds the saved stone, a spawn now would
be a second stone once it returns. Lines `cloudedborn: weather stone lot=.. skipped` and `stonepin: spawn held`. Tests in keepkinds (4 mutants, 2 pins).

## Task 3 (comment item 4), done
Verified: both memos key by (Sim id, object id) and nothing cleared them at a page-in. `CbPageIn` (success path) now calls `FailMemoPageIn`:
the lot's object ids (native lot vector) are dropped from `objfailmemo` and `poolfailmemo` (`ForgetObjects`, `ForgetPools`), line
`failmemo: page-in lot=.. forgot ..`. Forgetting only gives EA's answer back. Tests: `tools/selftest/objfailmemo/run.ts` (core cases + glue pin),
`tools/selftest/poolfailmemo/run.ts`. Inferred: a pool's object id is in its lot's native vector.

## Task 4 (comment item 5), done
Verified: `sBsVoodoo`, `sBsDragon`, and also `sBsHyp`, `sBsQueasy`, are keyed by the Sim object and were cleared only at a world load.
`BuffStatePass` (hourly) now drops entries of destroyed Sims first (`BsDropGone`, `BuffSharedStateCore.DropGone`), also when the Downtrodden
patch is missing; line `buffstate: dropped N table entries of removed Sims`. Live Sims keep their entry. New selftest
`tools/selftest/buffstate/run.ts` (scenarios, 3 mutants, glue pins), listed in `tools/selftest-all.ts` (one line).
Not done: the dead Sim's EA listener itself is not removed from EventTracker (EA leaves it too).
