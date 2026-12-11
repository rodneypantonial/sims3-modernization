# Handoff: desimsave-1211 (2026-12-11)

Branch `bugfix/desimsave-1211` from `bugfix/fargate-1211` @262c12747. No code written yet, nothing built. Merge of the harness edits waits until chain clouded-1208z ends. Logs: worktree merge-1208z-1211, `probe-out/queue/` (read only). Kill nothing there.

## 1. bp-desimsave-save (no reload)
Verified:
- The game was alive at the menu for 15 min. Apex log: 22:35:19.780 `World mode -1 -> 0`, 22:35:19.812 `0 -> -1`; every healthy reload checked goes `-1 -> 1` and logs `clouded: saveload source open ...nhd`. Neither happened here.
- `rewind: auto`: a snapshot was held from 22:32:53 to 22:50:47. docs/270 line 230: every file handle is duplicated into the rewind host.
- Save: result 0; DBPF index sound, all compressed entries decode. Copy: `game-copy/evidence-1211/CloudedFar-bp.sims3` (main checkout).
Inferred, not proven: the held handles stop EA from replacing CurrentGame.sims3, so the load fails and EA shows its load-error dialog. The dialog text was not captured.
Competing cause: EA menu reloads that never start without any rewind (commit ad7bfbd6a, 2 of ~10 on the EA laptop, root cause unknown). Also, this load_save had no "menu settle" wait; the settle lines in bp-desimsave-travel read "world shutting down true" at that point. Check whether repro.ts settles only before load_world.

## 2. Wayne Bumble (first priority: is an NPC lost from a save?)
- `farsimt4: Wayne Bumble has no Sim after the rebuild before story entry (conflict, must be 0)`: ts3native.log line 3433, at the quit. The save ended at line 3379. So the failed rebuild is in memory, after the file was written, and cannot have changed it.
- The saved file names "Wayne Bumble" 4 times in the script state (type 6b981ed; "Strummer" 3 times). A name is NOT proof that the SimDescription record is complete.
- Still open: test-load the kept copy and read Wayne back (SimDescription present, household, home lot, job Culinary level 2; `desim: reinstate ... why=load`). Until then: "no evidence of loss", not "safe".
- Likely code gap: `Ft4Wake` (FarSimT4.cs:118) has no IsWorldShuttingDown guard; line 163 resets takes only on the tick. Callers: FarHoldSims.cs:205, FarSimNraas.cs:75, FarSimT4.cs:148/198/268/273. KStory comes from FarSimNraas.cs:75. Confirm the caller before editing.

## 3. Harness work to do
- `rewindBlock` (tools/harness/queue-rewind.ts:49): block a job whose repro has `load_save` after its first playCut (held snapshot + save load). Add a selfCheck case and a mutant. Check travel and main_menu steps too.
- Dialog text: the autopilot handles dialogs only in a world (AutopilotHandlers.cs AutopilotStep). repro.ts should read pending_dialogs on a load_save wait at the menu.
- Fail fast: see save-reload.ts (ad7bfbd6a, 979a06277): 60 s grace, 2 samples 30 s apart.

## 4. bp-fargate-closed census (not diagnosed)
- Lot 0xF590003350CDCE20, page-in why=clouded-create, 97/98: missing MovieSetPiece id 0xF87500F636A3F9B0 on MovieSet 0xF590003358C12D70 slot 0xA820F8A6. Line from the save job's log: creator `MovieSet.UpdateVisualState`. Probably remade by EA like the door jig [inferred].
- Lot 0xF59000346014B4C0, page-in why=weather stone, 30/29: extra WeatherStone id 0xF87500F636A5D130 at 766.5,34.9,1518.5. A twin or a kept original; see the stone-pin lane (ea-stone-keep-1211).
- Net worth equal on both lots, so no money difference; that does not show the objects are safe.
- Pattern to copy: CbDoorJigs / CbKeptNote, CloudedBorn.cs ~1081-1112 (228c3a047).
- Same job also failed `far gate closed` 0 lines and step 14:11:45 "no reply to reflect_call": not looked at.

## 5. 26-fargate-rerun.sh.hold (not located; edit with Read/Write only)
Add: bp-desimsave-save with `"rewind": false`; a test load of the kept copy with the Wayne read-back; the item 4 jobs once fixed.
