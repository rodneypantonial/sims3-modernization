# lostsim-repair-1222: repair a broken Sim at a save instead of removing it

Branch `bugfix/lostsim-repair-1222`, base c12459cb1b (merge/clouding-fold-1221). Worktree `.claude/worktrees/lostsim-repair-1222` (has a game-copy junction: remove only with cleanup.ts).

## Done
- Household rule (point 1): `ClearNpcCore.History`, `CnTrace` in ClearNpc.cs, `sPlayedComplete` (mark id 1 in the played sidecar) in PlayedHouseholds.cs. docs/1024 has the decision rows.
- ts3fixes builds; selftest clearnpc ok, source shape 28/28. Mutant lines added, not run. Not run: selftest-all, gate, static review, game.

## To do (point 2 to 4), found by reading, not built
Causes of a failed rebuild (`DsMake`, DesimSave.cs), each needing its repair, one at a time, with a test:
1. Stale body: `d.CreatedSim` set but destroyed, so EA's `Instantiate` hands it back (SimDescription.cs, `if (CreatedSim != null) return CreatedSim`). Repair: null it.
2. Outfit: `Sim.OnStartup` destroys the Sim when the visible outfit is null or invalid. Repair: `d.Instantiate(at, otherValidOutfit.Key)`; change nothing on the description.
3. Spot: a homeless NPC with no `HasAt` returns false before any try; `EntryPoint`/`GetPositionInRandomLot` can throw. Repair: `Service.GetPositionNearLotCorners` of the active home (never a clouded lot).
4. Career/school [inferred]: `Sim.OnCreation` runs `CareerManager.OnLoadFixup` and `AssignSchool`. Set `mJob`/`mSchool` aside for the build, put back unless reading them throws; put back too when the build still fails.
- Not causes: motives (created fresh with each body). Traits, skills, family, relationships: no repair without writing over data. `AssignedRole` in the build path: not read.
- Household members go another way (`HhbSave`, switch `hhbodiless`): repair = DsMake twice, then reset. The new repairs should sit inside `DsMake`, so both ways get them.
- Kinds `kReadThrew`, `kScopeUnreadable`, `kFadeStuck` never reach a repair.
- Also: switch for the repairs (off = today), per-Sim log of what was reset, safe state after (SetObjectToReset, claims and far record as in `SaveMake`'s success path), refuse text already names the Sim, docs/index.md line, builds.json registration if a build ships, registry counters if any.

## Open
- [inferred] `GameStates.IsNewGame` true at world load; `played: add 1` accepted by native (parser takes any u64; not tried).
- Effect of point 1: towns started before this build never lose a Sim.
