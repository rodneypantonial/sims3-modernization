# copy-first-save-1227: review fixes, open steps (2026-12-28)

Rule: never stop the player (warn, copy, repair after). No game, selftest-all, gate-check or push by the builder. src = mods/ts3fixes/src.

## Done
1. `CloudedSaveGuardCore.Bare` cuts at `:` (`X.sims3:World` after a trip home / Edit Town), `SgSameName` compares both sides bare. Commit 4f8f0017d; mutant killed.
2. `SeparateSaveHook` (all of `ApplySeparateSave`) is installed whenever `sCbSaveHooked`, also with `kCloudedSeparateSave` off. With `Separate` false (EA method missing) a copy that fails at the write now says `kNoCopyNoSave`. saveguard/sepsave pass (426, 394); switch mutant killed.

Noted, not changed:
- `Compaction.CompactGo` passes `LoadFileName` with the `:World` suffix to `GetSaveFileDetails`: compaction fails closed after a trip home. Pre-existing.
- A refused write during `WorldChange` returns silently from `SaveHook`; a town move shows EA's ForceMoveCancel notice, a kGame save while travelling shows none [inferred: EA blocks saving then].

## Open, in this order (commit after each, last line `Assisted with AI`)
0. saveaudit: full run had one FAIL (mutant failed-copy-silent hit the comment); anchor fixed and that mutant killed by hand (exit 8). Rerun `node tools/selftest/saveaudit/run.ts` once (about 10 min, run in background) before handing on.
3. MAJOR. src/DisposeSpread.cs:202-209: a queued save fails, the notice fires, and the held quit or load runs at once: progress lost unwarned. When a queued save throws or returns false and a quit/load is held, try once more under a new name (existing separate-name path), then let the quit go. If that fails too, do what EA's own save-and-quit does on a failed save; read it in the IL of 1.67 and 1.69 and say what it is. Either way the player's next quit goes straight through. No dialog of ours.
4. MINOR, all:
   - cancelling the name dialog of a queued Save As must not say the save did not happen, and is no failure for step 3;
   - copy and new-name write both fail (disk full): show a notice (CloudedSeparateSave.cs ~182-200; check `name == null`/`kSepFailed` paths cover `fresh == null`);
   - a held quit shows a short notice that the game quits after the save;
   - compaction's own reload (Compaction.cs:226) must not be held;
   - the queue and the quit hold get their own switch, default ON, by the lane's conventions;
   - `.keep` copies (native savewrite.cpp:579): never delete one automatically. Once per session tell the count, total size and folder when past 2 GB. Use an existing native file-size op; if a native change is needed, report it instead;
   - stale texts: Instantiator.cs:1107, CloudedSeparateSave.cs:36 area (both still say a save is refused / separate save not possible; say also that `kCloudedSeparateSave` off changes nothing while the save guard is armed), PLAN.md separate-save row, docs/index.md 1061 line, stray section sign on the section-236 line; unused `kKeepRefused` (also in the saveaudit stub).
5. Check in IL whether the `SbWait("save as")` sleep in EA's Save As task (CloudedSeparateSave.cs ~74) can be written into a save (saves write stacks of only Sim, OneShotFunction, AlarmOneShot tasks: LoadSaveManager.SaveObjectStack, GetProxy). If it can, move the wait.
6. Papers: fix-ledger rows for the quit/load hold and copy-now commits, PLAN.md, docs/1061, this file. Commit 1e3c188d7 lacks `Assisted with AI`: reword only if no file (builds.json, ledger, docs) names it or a later commit of the branch, else leave and say so.

Then compile 1.67 and EA 1.69, run savebarrier, saveguard, sepsave (in saveguard/run.ts), saveaudit with new cases and mutants for 3. Do not touch CloudedTravelHold.cs (lane C:\ts3wt\thwait-save-stack-1228).

Untracked `.scratch_edit*.py` in the worktree root predate this run; a hook blocks deleting them. Scratch of this run: C:\ts3wt\scratch-cfs (mut.py runs one `// mutant:` line).
