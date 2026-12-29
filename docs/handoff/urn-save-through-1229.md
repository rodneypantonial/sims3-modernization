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
