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

## 2026-12-31 (branch merge/clouding-final-1231: superseded pins, proof already on record)

| queue | why archived | replaced by |
|---|---|---|
| hhcleanup-keep-ea-rerun4-1230 | passed 12-30, 3 of 3 jobs (chain144-household) | none; the run is the proof |
| hhnull-early-1230-ea | passed 12-30, both jobs (chain145-hhnull) | none; the run is the proof |
| quit-reload-join-1229-quit-ea | passed 12-29, 4 of 4 jobs | `docs/data/results/2026-12-29-queue-quit-reload-join-1229-quit-ea.ea-laptop.md` |
| quit-reload-join-1229-reload-ea-rerun3-1230 | passed 12-30, both jobs (chain139-compaction) | none; the run is the proof |

## 2026-12-30 (branch bugfix/homewake-force-test-1230: run rerun8)

| queue | why archived | replaced by |
|---|---|---|
| clouded-visited-lots-1228a-rerun8-20261230 | run 2026-12-30 on cvl-make-pick-r3-1230 (results in the cvl-make-pick-r2-1230 worktree), build since superseded | cvl census rerun9 (make picks a resident with a body) |
## 2026-12-30 (branch bugfix/vcr-pick-src-1230: repin to visitorclear-check-resume-1230)

| queue | why archived | replaced by |
|---|---|---|
| clouded-visited-lots-1228a-rerun8-20261230 | run 2026-12-30 on cvl-make-pick-r3-1230, build since superseded | clouded-visited-lots-1228a-vcr-1230 |

- 2026-12-30: clouded-visited-lots-1228a-rerun10-20261230.json, clouded-visited-lots-1228a-census-rerun9-20261230.json, clouded-visited-lots-1228a-vcr-1230.json: superseded by clouded-visited-lots-1228a-combined-1230.json (one combined pin), never run from this branch.
- 2026-12-30: clouded-visited-lots-1228a-rerun9-20261230.json: its `cvl-townie-1228` is in clouded-visited-lots-1228a-combined-1230.json, never run.
- 2026-12-31: clouded-visited-lots-1228a-combined-1230.json: run, townie setup failed with `unloaddesimhomewake` off; replaced by clouded-visited-lots-1228a-rerun11-20261231.json.

- `clouded-lot-visitors-1227.json` (2026-12-29): replaced by `../clouded-lot-visitors-ea-1228-ea169.json` (same repros `visitor-count-ap` / `-bp`, same ini and log rules, EA 1.69). Its pin `ts3fixes.package.clouded-lot-visitors-1227c` is not on the test PC. It was never run; a Steam 1.67 run needs a new queue file.
