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

## WIP 2026-12-29: review fixes, code written, NOT compiled, NOT tested
Edit applied by script; only `git diff --stat` was looked at.
- Point 1: mutant line for "a failed copy is silent" updated to the `!urnOnly` string. Not yet checked: every mutant line near the changes matches exactly once.
- Points 2, 3: `SgSayUrn` (once per save name, again when it gets worse, cleared in `SgShortReset`), new state `kUrnNotTried`, comments reworded.
- Point 4: native op 34 (`SwUrnSave`) renames `<save>.sims3.backup` to `.keep-<UTC>` only when its names/sizes/write times equal the old save noted by op 27; once per save name (`sSgBackupKept`).
- Point 5: native op 33 answers 2 when free space < 2 * old save + 64 MB; managed then writes under a new name (`kUrnNoRoom`), same conditions as a lot refusal. Why: EA deletes `.backup` before copying and the old save before copying (docs/15 step 8/9). Whether EA goes on after a failed backup step was not settled in disassembly [inferred].

Left to do:
1. Native test in clouded-test.h next to the op 25 block (~line 2630): `g_swFreeTest = 0` gives op 27 = 2 and leaves the save alone; op 27, copy folder to `.backup` with CopyFileW, op 28 = 1; stale backup, absent backup and absent old save give 0; `.sims3` untouched.
2. Managed tests: three saves in a row give one notice; copy then no copy gives a second; move text says no copy was made; no room returns 11 with `sSgKeepOld`; op 28 only for a failed copy. Each must fail on 17493b023. Fake `CloudedIc` stubs must answer ops 27/28. Harnesses that lift `SgKeepWrite` need `SgSayUrn`, `SgUrnOp`, the two dictionaries. `SbRun`/urn tests: tools/selftest/saveaudit/run.ts ~394-545; saveguard/SaveGuardTest.cs.
3. Run saveguard, saveaudit, savecomplete, native selftest; compile ts3fixes and native (Steam, EA).
4. PLAN.md line, docs/index.md line, fix-ledger row, builds.json if needed.

## Verified 2026-12-29 (after the stop below)

Carry ops renumbered 27/28 to 33/34 (`save-join-1228` uses 26-28, `save-lock-retry-1229` 32). Native Steam (with selftest) and EA retail build; ts3fixes resolves 0 missing refs on Steam and EA; saveguard, saveaudit, savecomplete pass; the 37 mutant markers near the changes match once. Items 1-4 of "Left" are done. The open point stands. NOT RUN in game.

## Stopped 2026-12-29 (context limit)
Done: ts3fixes compiles for Steam (0 unresolved refs; before the one-line fix below). `saveguard` passes with the new urn cases (16 of them fail on 17493b023 sources). Fix: once `.backup` was kept, a later failed copy of that name no longer says no copy exists (72f8ba348).
Written, NOT compiled or run: native ops 27/28 test in `clouded-test.h` (before the op 24 block).

Left:
1. Native build for Steam with the selftest (`native/ts3native/build.cmd`; the earlier run was stopped during the selftest, its log had no error), then retail and EA.
2. Recompile ts3fixes Steam and EA (`TS3_REF_DIR=game-copy/assemblies-ea169`).
3. Run saveaudit and savecomplete; check each mutant line near the changes matches exactly once; check ops 27/28 are free in `save-join-1228` and `save-lock-retry-1229`.
4. PLAN.md line, docs/index.md line, fix-ledger row, builds.json if needed.

Open point: on a town move where the copy cannot be armed (arm 0), op 28 does not run (no failed copy), so `.backup` holds the urn only until the next save; the notice says to copy it.
