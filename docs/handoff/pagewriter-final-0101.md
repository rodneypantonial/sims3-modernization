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

## Left
1. Read the summary, repair red checks.
2. Merge the later follow-up of join2-review-0101, if any.
3. Full selftest, gate, registered build, game run: not done on purpose.
