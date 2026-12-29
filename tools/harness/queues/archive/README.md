# Archived queues

Finished, replaced or old-build queues. Table with class and proof: docs/data/queue-archive-1212.md. An archived queue must pass `queue.ts --dry-run` and `test-audit.ts` again before it moves back to the parent folder.

`save-pagein-first-1224.json` (2026-12-29): its one job expected a refused save; `clouded-save-refused-sv` was rewritten at 680cd824a. Replaced by `drafts/save-ceiling-forced-1229-ea.json.draft`.

## 2026-12-29 (branch bugfix/quit-reload-join-1229, Rodney: archive old test queues)

| queue | why archived | replaced by |
|---|---|---|
| atlas-houseboat-ip-1127 | Atlas parked; no results | a fresh queue when Atlas resumes |
| atlas-pond-world-1127 | Atlas parked; no results | a fresh queue when Atlas resumes |
| atlas-rebase-p3-1126 | Atlas parked; no results | a fresh queue when Atlas resumes |
| atlas-window-restore-1127 | Atlas parked; no results | a fresh queue when Atlas resumes |
| boatroutenull-ip-1127 | old pins gone, NOT RUN; still an open test | draft `../drafts/boatroutenull-ip-rel1229.json.draft` |
| lc6a-perlot-correct-1123 | old pins (m1123 set), NOT RUN; still an open test | draft `../drafts/lc6a-perlot-correct-rel1229.json.draft` |
| footprint-ghost | run 2026-11-07, results doc shows PASS rows | `docs/data/results/2026-11-07-queue-footprint-ghost.md` |
| golive-final | early go-live run for a build nobody will run again | the golive-unseen queues |
| golive-unseen-gate2 | run 2026-11-07; go-live decision in PLAN.md (`autunseen`) | its credit2, credit3 and pace follow-ups |
| mem-suspects-verify | run 2026-10-25 on an old leak-suspect build; catalogue job never passed | none; write a new one if the suspects return |
| master1112b-verify | run 2026-11-12/13, every job PASS after reruns (PLAN.md) | done |

## 2026-12-30 (branch bugfix/quit-reload-join-1229: superseded reload queues)

| queue | why archived | replaced by |
|---|---|---|
| quit-reload-join-1229-reload-ea | run 2026-12-29 on adb8d8875, FAIL; wait without a progress guard | quit-reload-join-1229-reload-ea-rerun3-1230 |
| quit-reload-join-1229-reload-ea-rerun1-1230 | run 2026-12-29: job 1 PASS with the switch off, job 3 FAIL (no compaction on `SaveGame(true)`) | quit-reload-join-1229-reload-ea-rerun3-1230 |
