# pagewriter-final-0101: page writer and joined clouding branch merged

Worktree `C:/ts3wt/pw-final-0101`, branch `merge/pagewriter-final-0101`. Logs: `C:/ts3wt/_selftest-logs/pwfinal2-0101-*`.

## Merged
1. bugfix/pw-duet-n-0101 0be614f2d4 (1dd1742367), no conflict.
2. bugfix/pw-stuck-0101 97ac09559e (9e65197f42), no conflict.
3. bugfix/join2-review-0101 e67984b0f1 (4da6e794e5). Conflicts: PLAN.md and proven-fixes.txt (both blocks), PatchHandlers.cs
   (own page and trip resume names), CloudedFrozenPageOut.cs (FpoReset, FpoFClear: both), repros.json (by id: 2426 rows,
   2 from the page writer, 3 from the joined side, no row changed by both).

Line comparison: `pwfinal2-0101-lines.txt`. Lines named there are combined lines, the same change on both sides, or the
repros.json format change of the base. No lost line found.

## Changed after the merge
The own-page answer said only "own-page stays". The reason is now added, so "(retry)" and "(stays)" reach the born second
pass and the trigger as on EA's path. Text check with mutant in `tools/selftest/recloud/run.ts`.
Open: a lot that our writer refused also has a pause of 40 s or more; a second pass try inside it gets
"REFUSED own page pause" without "(retry)", so the second pass does not ask again. The lot stays loaded for the trigger.

## Checks
`node C:/ts3wt/_selftest-logs/pwfinal2-0101-run.mjs [names]` runs all checks one at a time; results in `pwfinal2-0101-summary.txt`
(END line = finished). Rerun one by its name. fx logs: check the edition in the log, the references are `assemblies-ea169` and `assemblies`.

The native Steam and EA checks pass only with the line "selftest ok" in the log. Retail has no selftest, it is only built.

## Repaired after the first run
1. householdexempt: two scope sites were listed twice in sites.json (both sides had reviewed them).
2. recloud: the replacement column of the 1209 text table now runs (127 of 127 caught). It is still a text check: it does not
   run the code of `RtNcAsk`.
3. Steam native selftest: satb-test.h stopped with 0 reads because the reader thread started after the writer had finished.
   The writer now goes on until the reader has read. Test only. Log of the failure: `pwfinal2-0101-native-steam-satbfail.txt`.
4. `FpoFCancelWhy`: the cancel out of live mode also runs on EA's path, and the second pass dropped the lot. The reason is now
   "not-live (retry)": the second pass queues the lot again (at most 3 tries) and waits for live mode before the next try.

## Behaviour change without a switch
`RcDropThrew` (CloudedRecloud.cs): `sRsf.StillLive` now runs after the `sRcLots` entry, before it ran first. It reads the game and
can throw; the lot must have its entry by then. This is active with `cloudedownpage` off too, for every drop that throws.

## Left
1. Full selftest, gate, registered build, game run: not done on purpose.
2. Open points of `cloudedownpage`: row in PLAN.md, "Clouding switched off, to fix".
