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

## Agent 2 (2026-12-22): read only, no code changed

### Point 1: where the played set and mark live
- Sidecar only: `<Documents>\Electronic Arts\The Sims 3\ts3native\played\<key>.txt` (`native/ts3native/played.cpp`). Nothing of ours goes into the save. No move needed.
- Missing or unreadable file: empty set, no mark 1, "history unreadable", never removed. OK.
- **Gap, build first: a stale file reads as complete.** A session without the mod (or [UserDiag] off), or another town saved under the same name by an unmodded game, keeps mark 1 but lacks households. The trace check covers only part. Also unsafe: `PlParse` skipping a bad line, or a full set (kPlMax) dropping an add, still leaves mark 1.
- Fix designed: a save seal, mirroring the `stone` lines. Native: `played: seal <n>` (stored as `# seal <n>`, replaced each time) and `played: sealis <n>`; `PlStoneOf` can take the prefix. Drop id 1 from the set on a bad line or a full set. Managed: seal = SimClock current ticks, sent after a successful non-travel save (`CloudedBorn.cs` line 1920, `if (r == 0 && !travel)`, after `PlayedSyncKey()`), only while `sPlayedComplete`. At load of a town that is not new: complete needs mark 1 AND `sealis(now)`. A stale set is then never sealed again, so it stays incomplete. Every mismatch errs to "never remove". [inferred, not run] the clock at world load equals the clock at the save.
- `SaveGameHook` exists only when `sCbSaveHooked` (CloudedBorn.cs 408); without it no seal, so never remove. Safe.

### Point 2: facts read in the decompiled code
- (a) `Instantiate` returns `CreatedSim` when not null [verified]. `Sim.Dispose` sets `mSimDescription.CreatedSim = null` unconditionally [verified], so a LATE Dispose of the old body would unlink the new one. Repair: only when `DsDoomed(d)`, `Simulator.Sleep(0)` first, then `d.CreatedSim = null` if still doomed; check `DsHasSim` after. The setter assigns before `Household.OnMemberChanged` [verified]: on a throw, put the old reference back.
- (b) `Sim.OnStartup` (Sim.cs ~52998): visible category None (or a transform buff) and `GetOutfit(category, index)` null or invalid: `CreatedSim = null; Destroy()` [verified]. Repair: `d.Instantiate(at, key)` with the key of another valid outfit (Everyday first, not Supernatural, not the default key). Passing a non-default key leaves `mDefaultOutfitKey` alone [verified].
- (c) Spot: `Service.GetPositionNearLotCorners(lot)` of the own home if in the world, else the active home; never a `CbOut` lot.
- (d) `OnCreation` calls `CareerManager.OnLoadFixup()` then `SimDescription.AssignSchool()` [verified]. `Career.OnLoadFixup` indexes `SharedData.CareerLevels[branch][level]` unchecked [verified], so it can throw inside `OnCreation`. NOT yet confirmed that a throwing `OnCreation` fails the rebuild: read `GameObject.cs` ~6161 (the caller's try/catch) and `ScriptProxy.cs`, and `GlobalFunctions.GetInitializedScriptObject` / `CheckForFailure`. If it does not, leave (d) out.
- Placement: inside `DsMake` (DesimSave.cs 264), after the normal try fails, so both the NPC path (SaveMake success path drops the far record and sets `r.Old`) and `HhbSave` get them. After a repair: `SetObjectToReset()`. `CnReal` must not count a try blocked by a stale body as real (it already does not).

## Left
Seal (with native build and test), repairs a, b, c, d, their switch, selftests and mutants (incl. the never-run `History` ones), static review, docs/index.md line, selftest-all, gate. Nothing else was run this session.

## Agent 3 (2026-12-22): steps 1-6 built
- Save stamp: `played: seal|sealis <clock>`, last line of the sidecar; bad, cut or full set loses mark 1 (970d83c5a1). Travel saves are not stamped, so a travelled town counts as incomplete from then on (errs to never remove). [inferred] clock at load equals clock at save.
- Switch `repairlostsim` (`kRepairLostSim`, OFF): `DesimSave.cs` `DsRepair`, only on attempt 2 after the normal try. Frame `ClearNpcCore.Repair`. Link, outfit, lot-corner spot, reset; one log line per Sim (84cacafce4 .. 57e4fbfffa).
- Stale body: old Sim disposed before the build, then its private `mSimDescription` cleared by reflection [inferred safe: a second Dispose may throw after skipping the description block]. Needs a static check or game run.
- Career/school repair: left out, unconfirmed.
- Passed: ts3fixes build, clearnpc selftest, source shape 31/31, native selftest (step 1).
- NOT run: all mutants (selftest scope guard denies lane agents; `// mutant:` lines are in ClearNpcCore.cs, for the merger), selftest-all, gate-check, native ASI build and builds.json, registry counters (none added), game.
- Left: static review entry and pre-mortem in a doc, selftest-all, gate, build registration.
