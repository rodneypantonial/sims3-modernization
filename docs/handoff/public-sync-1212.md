# Public sync 2026-12-12: CI failures of PR 1060

Do not name the held-back recording tool in this file: the sync refuses any file that does (`banned` in tools/public-strip.json).

State: public PR 1060 is open and blocked (CI run 48945228474, job `node`). Never merge it with --admin. Master 0b536f7ba is merged into this branch.
The log shows FIVE failures, not four; three are caused by the scrub and strip, not by Linux.

| Check | Cause | Linux (docker node:22.18-bookworm, stripped + scrubbed tree) |
|---|---|---|
| proctree | killTree killed only the pid on POSIX; then the check deadlocked on a circular import | pass |
| gate-check | same killTree; then `git notes` had no identity in its temp repo | pass |
| reap-watchers | the scrub rewrote a made-up home path; then the fixture used pid 1 as a live parent; orphans adopted by systemd --user or WSL /init were missed | pass |
| selftest-all (missed before) | selftest-pure.txt listed tools/mts-helper files, which are export-ignored | pass |
| queue-wiring-selftest | the scrub rewrote a regexCases line; then the dry-run refused without game-copy, worlds and reach keys | NOT yet green |

publish-public, queue and waitfor self-checks also pass there (queue before the last queue.ts edit). macOS is unverified (same `ps` code path).

## Left
1. queue-wiring-selftest on Linux: the last run (with the missing-world reach waiver in queue.ts) hit the 300 s limit without a result. Run it
   in docker on a stripped tree with output to a file. Waivers apply only to `--dry-run --no-preflight`.
2. A full `node tools/selftest-all.ts --ci` on Linux: not run, only the checks above were.
3. `run-mutants.ts` for proctree/queue/reap-watchers after the last edits. Not while another worktree runs mutants: repairInflight() has no
   liveness check and reverts the other run's live mutant (seen 2026-12-12 16:12 in compile-repin-1212, pid 31648).
4. Full `selftest-all.ts --timing`, gate-check --base master, merge to master (game and chains idle), then
   `node tools/publish-public.ts sync --message-file <f> --yes`. That opens a new PR; close 1060 when it merges.
