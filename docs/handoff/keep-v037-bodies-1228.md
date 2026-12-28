# keep-v037-bodies-1228 (bugfix/keep-v037-bodies-1228, from ef909e57f, not merged, not pushed)

Done: merged oldframes v0.3.7 base (74157c74f); kept released v0.3.7 bodies as _v037 for BDlHook.RemoveHook, DoorGenHouseholdHook.AddHook, BDvHook.DisposeHook, CbLotHook.MoveInHook/MoveOutHook, DrPlDestroyHook.DestroyHook; hookbodies compares v0.3.5, v0.3.6, v0.3.7 and fails on an unlisted release tag; four #locals@v0.3.7 lines (false matches, checked).

Notes [verified by source comparison]: the old copies call only helpers that exist with the same signature. CbFirst changed (more thorough page-in) and is correct to call; The copies skip what HEAD added around the call (FsnTouch, UdHouseGone, MgLot/HlPageSync/RsMoveIn, destroy diagnostics), as the released body did.
Left out: LsfGhostHook.GhostHook. Its released IL equals BfxSingedHook.AddHook of v0.3.5, v0.3.6 and v0.3.7, so a copy makes a dropped BfxSinged frame resume in GhostHook_v037 (oldframes FAIL, 1 per base). A save asleep in GhostHook restarts once and LsfMarry (ghost made marriageable) is skipped; it needs its own v0.3.7 acceptance line.
Seen, not changed: DoorGenHouseholdHook.AddHook at HEAD calls FsnTouch twice.

## Acceptance lines (allow.txt)
Rodney 2026-12-28, relayed by the coordinator: one transient restart is accepted for v0.3.7 saves. Added 41 restart lines and 52 technical lines carried from v0.3.6 (cannot sleep, stub, lands by name).
NOT accepted: LsfGhostHook.GhostHook. hookbodies FAILs on it for v0.3.7 until Rodney decides.

## GhostHook verdict (2026-12-28): lasting, no exact repair, narrow window
- LsfMarry (LifeStageFix.cs) sets SimDescription.Marryable after Urnstone.GhostToSim, which brings a ghost back to life (not GhostToPlayableGhost; that sets it itself). Both switches default on, so household Sims too.
- Marryable is saved (SimDescription::LoadFieldMarryable) [verified]. In the two gameplay DLLs only GhostToPlayableGhost, genie, death and service NPC code write it; nothing sets it again for a revived Sim at load or later [verified, IL writer list].
- GhostToSim can sleep (call graph: Household.AddSim outfit build reaches Simulator.Sleep; also its modal dialog) [verified statically; not seen in a run]. A save inside that window is possible [inferred].
- No repair added: the state left (alive, not marryable, contactable) is not unique to this skip (same as EA without our fix; LifeStageFixCore.StuckUnmarryable: counted, never repaired). A repair could not keep from changing Sims EA or a mod left unmarriageable [inferred].
- Recommendation: accept it for v0.3.7 (result equals the unmodded game for that one Sim; `stuck-unmarryable` in lifestagefix status counts candidates).
- DoorGenHouseholdHook.AddHook's second FsnTouch: redundant merge leftover, harmless (the second sees the Sim awake); only with farsimnraas off or a wake conflict it counts and logs twice.

## Not checked
No game run, no selftest-all, no gate. Effects of the 41 accepted restarts: taken from bodies.md and the 2026-12-26 harm review, not re-reviewed.
