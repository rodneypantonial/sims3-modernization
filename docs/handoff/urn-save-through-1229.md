# Urn-only saves go through (bugfix/urn-save-through-1229)

Base: merge/clouding-final-1229 @1c66260fa. Not run in game, no gate, no chain, no fold.

## Change
- `SgKeepWrite`: `strict` now needs a lot (`sh + ns + ouNew > 0`); a grave urn alone is written. Checks that threw are in `ns` and stay refused. Lot cases are unchanged.
- Unarmed, urn-only: the copy is tried at once (op 19) even with a separate save available.
- After the write one notice says a grave may be missing, and whether a copy was made (`<save>.sims3.keep-<time>`; native gives managed no exact name), was made earlier, or could not be made.
- `SaveHook`: a refused save of a late owner (`SbLate`) was silent; it now says `kSepFailed`. Reachability [inferred], selftest covers the branch.

## Native, read in savewrite.cpp [verified by reading]
- `strict=1` with copy result -1: the info step fails before the package write and before the game's backup and copy steps. Nothing is written.
- `strict=0` with -1: the write proceeds as an ordinary EA save. Result 2 = no old file.
- No result -2 from op 13 on this base.

## What can still be lost
No copy (disk full, save hooks off) and urn-only: the written save lacks the urn and its dead Sim. The previous file is only in `<save>.sims3.backup`; the next save of the same name replaces it (docs/1071), and then no file on disk has the urn. `BornUrn` logs ids only, not urn data. A disk-full failure inside EA's own write or backup steps behaves as in the unmodded game [inferred, not tested].

## Port to the save join (save-join-1228 @9b2928fe0, read only)
- The `strict` condition and the `!strict` copy-now test apply there too.
- Its added refusals (`else if (over)` near :1335, `res == -2` near :1389) must not be reached by an urn-only write: `over` must require a lot, and native must not be told to refuse (no set-aside-or-fail) when only urns are left out.
- Its set-aside (rename, needs no free space) would keep the urn's last good file when no copy is possible; use it for urn-only instead of relying on `.backup`.
- Carry over the urn notice (`UrnNotice`), and clear `sSgKeepUrn` once per write.

## Second review fixes (2026-12-29)
- Copies and notices are tracked per save name and urn id (`sSgUrnOut`, `sSgBackupKept`, `sSgUrnTold`), reset at world load. A new urn id gets its own op 34 and notice.
- A town move with no armed copy tries op 19; the move still goes on.
- Op 34 = -1 (`.backup` held): native keeps the note, managed tries once more at the next save before the write, then says so. A 0 is logged by native.
- Finding "a new fallback name at every save on a full disk": not reproduced by reading `CloudedSeparateSave.cs`, not tested [inferred]. The next save reuses `sSgOurs` while nothing more is lost. A failed retry that leaves a partial folder could still move to another name [inferred].
- Seen on the way [inferred]: the save over `sSgOurs` counts as copy held, so the free-space check (op 33) does not run for it.

## Tests
saveguard, saveaudit, savecomplete pass; the five new or updated urn checks fail on fef16241e's `CloudedSaveGuard.cs`. The native checks (log on 0, second try after -1) were not run on the old native. ts3fixes compiles for Steam and EA; EA 1.69 asi builds with `/DTS3A_TABLE`. New `mutant` lines are not run (mutants run at the fold).

## Not done
builds.json registration, queue, gate, game run.

## Third review fixes (12-29)
- Done: returned urn drops out/kept/told/pending keys (SgUrnBack); pending backup retried with op 35 until kept or gone (told); native holds the note per save name (4 slots); "gone" only marked for urn-only writes or a kept copy; e254b9374 cherry-picked.
- Tests: saveguard 576/576, shape 43, saveaudit exit 0; on f2bdd98ec sources 570/576 (6 new fail). Trip case passes on old code too: the trip name ("x.sims3") never equals the urn key ("x"), so that part of the finding had no effect (read).
- Left: ts3fixes Steam and EA compile, savecomplete suite, native build/selftest result of 4804da98c, register, push.
- Native build of 4804da98c: compiled; selftest hit the 590 s timeout on a loaded machine (exit 124, no assert seen). Rerun it.

## Design: one rule from disk (bugfix/urn-keep-disk-1229, replaces ops 33/34/35 and the urn memory state)

Rule: a write over a save that may hold a grave the game no longer has happens only after that file is copied (town move: copied or renamed) to `.keep-<time>`; if neither works, the save goes under a new name. "May hold" is the default: only a note on disk says otherwise. Keep files are never deleted or bounded.

Note: `<user folder>\ts3native\urnkeep\<name>.sims3.txt`, 8-byte signature of the save folder, then 8-byte urn ids. Signature 0 = hold (keep before any write over it). Signature + ids = the file with that signature needs no new copy while every missing urn is in the ids. Missing, unreadable or stale note with a missing urn = keep.

Native ops (name from KeepFrom; the lost-lots lane uses 32 and 36, no clash): 33 adds a missing urn id to this write's set (0 empties it); 34 before a write (0 copy only, 1 copy or rename, 2 only mark hold); 35 after a completed non-travel write (ids missing: note the new file; none: note removed).

Write order in SgKeepWrite, every kind but the hold: 33 ids; if urns are missing and the loaded save is not the target (trip, Save As, new name), 34/2 on the loaded save; 34/0 or 34/1 on the target; -1 and a new name possible: nothing written here, SaveHook writes a new name; else write; 35.

| Fails | State left | Grave |
|---|---|---|
| copy (disk full, lock) | hold note, old file untouched, new name | kept in old file |
| copy and rename (town move only) | hold note, move writes over it | LOST, told |
| note write | no note = next write with the urn missing copies again | kept |
| crash after copy, before or during write | keep file | kept |
| crash after write, before 35 | stale signature, one more copy | kept |
| exit, reload, save again | note on disk | kept |

Residual: the note is lost AND the copy failed (disk full) and the player later loads the new name and saves over the old one: that file is not protected. Clouding switched off: notes are not read.
