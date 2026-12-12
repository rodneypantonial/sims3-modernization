# Save-loss fix: first game run (2026-12-13 00:15 PHT, stopped at the context cap)

Branch `bugfix/save-paged-empty-1212`, worktree `.claude/worktrees/save-paged-empty-1212` (has a `game-copy` junction, remove only the link). Nothing is armed, nothing was started.

## Done
1. Tests branch merged (891e5cf67), no conflict.
2. `cloudedsliced` and `cloudinggates` were red on a51a05941 too: outdated pins, fixed in 91134ebc9, both green. The save guard did not cause them.
3. Build `0.36.350-savepaged1212` from 44be84bc9, set `save-paged-empty-1212` (asi, ini, ts3fixes, ts3agent; lineage `save-guard`). 349 stays free for int1212d. Native selftest ran inside the build.
4. `clouded-saveload-sv` checks every lot in the saved .nhd after each of its three saves (`save_lot` with lot "all"): healthy = 134 lots, at most 7 without objects; the faulty save has 8. `lot-check.ts` mutants 3/3 killed, `repro-wiring-selftest` ok.
5. `tools/harness/queues/save-empty-lot-1212.json`: DRAFT, 5 jobs, about 96 min (20, 20, 16, 18, 22).

## Left, in this order
1. Dry run of the queue. One try with a 100 s limit printed nothing, not even an exit code: result unknown. Run it without a limit and write the output to a file.
2. `test-audit.ts`, `queue-wiring-selftest.ts`, then the lane gate stage A as for 1212c (`integration-1212c.md`, "Ninth agent"). No waiver. `selftest-all` was not run on this tip.
3. Read in the dry run whether `kCloudedRecloud` is in the "settings on" line of the package. The queue requires it; it was not checked.
4. Backlog script after `27-int1212c-night-nosave.sh`: first as `.hold`, own backup first, hashes of the real Saves before and after each job.
   `nosave-guard-1212c.cjs` (probe-out/queue) stops on any change in Saves. This queue writes harness copies, so check first which folder the game saves to and which names the guard must allow.
5. Order with 27: it was started at 23:57 PHT by somebody else (track.ts status). It runs one `chain.ts` per job and waits only for "no game" in between; it reads `hold.ts` once, at its start. Not checked: whether `chain.ts` / `queue.ts` wait on a hold at a job boundary and whether our own queue would then be held too. If that is unclear, arm directly after 27.

## Decisions to confirm
- Stop on FAIL: only job 1 (healthy saves) stops the queue; a, b, c and d are separate answers.
- Dead Sim in the ErrorTrap report: `scriptErrorsReport`, so each job gets its own REPORT line and the report does not fail the job. The regex refuses reports with an exception or a stack frame. The de-sim switches stay at their defaults.

## Known
- The 1212c `sv-core-saveload` failed on `load-now lots 10 failed 10 (hold refused)`. `EndLoadHook` on this branch no longer does a second load-now while a hold exists, so job 1 also tests that fix [read in the source, not run].
