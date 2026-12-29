# Handoff: stereo-keep-1229 (2026-12-29 PHT, not run in game)

Done: slice-absorb and takeout-endframe merged; builds stereo-keep-1229c-ea169 (asi, fixes, agent); queue
`stereo-keep-rerun2-1229-ea` repinned with the ring-off job; dry run exit 0 (docs/405 §36.1).
Next: gate slot, then run. Mutants for the two `// mutant:` markers at `DeferEndScan` not run (lanes are refused by
hook); the merger runs them at the fold.

Suites on 1229c tree (recloud, cloudedsliced, slicequeue): still running at 23:13 PHT, logs in %LOCALAPPDATA%\Temp\stereo-keep-1229\<suite>.log; check they end 0 before the gate.
Gate base: 108ae5a2e (merge-base with merge/clouding-final-1229; its tip 319cbc4ef is not in this branch).
