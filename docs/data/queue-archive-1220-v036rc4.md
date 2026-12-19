# Queue archive 2026-12-20 (merge/v036rc4-1219)

Three rc3 Steam queues that the rc4 gate (`gate-check.ts --base release/0.3.6`) picked and whose dry run fails under the repro-sim-wait gate rule: rc4 changes the repro `npcloopexit-venue` (npcstall venue folds), which now waits on Sims without `setup_sims`. All three ended before rc4 (chains v036rc3, v036rc3-rerun1, v036rc3-rerun2, exit 1, finished 2026-12-19) and are replaced by `v036-steam-v036rc4b-1219` (rc4 set v036rc4b-steam167). Moved with `git mv` to `tools/harness/queues/archive/`; logs, verdicts and the rc3 result note stay. An archived queue must pass `queue.ts --dry-run` and `test-audit.ts` before it moves back.

| queue | why the gate picked it | why it is archived |
|---|---|---|
| v036-steam-v036rc3-0306 | names the repro npcloopexit-venue, changed in rc4 | rc3 full suite on set v036rc3-steam167, ran 2026-12-19 (docs/data/results/2026-12-19-queue-v036-steam-v036rc3-0306.md); replaced by v036-steam-v036rc4b-1219 |
| v036-steam-v036rc3-rerun1-1219 | same | rc3 rerun 1, ended 2026-12-19 08:30 UTC, its rows are rerun again in later rc3 reruns and in the rc4b queue |
| v036-steam-v036rc3-rerun2-1219 | same | rc3 rerun 2, ended 2026-12-19 09:17 UTC, same |
