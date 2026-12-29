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

## Tests
saveguard, saveaudit, savecomplete pass; ts3fixes compiles for Steam and EA. Old sources fail the new and updated urn checks. The mixed urn-plus-lot check passes on old and new on purpose. New `mutant` lines are not run (mutants run at the fold).

## Not done
PLAN.md, fix ledger, builds.json registration, queue, gate, game run.
