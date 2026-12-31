# Archived queues

Finished, replaced or old-build queues. Table with class and proof: docs/data/queue-archive-1212.md. An archived queue must pass `queue.ts --dry-run` and `test-audit.ts` again before it moves back to the parent folder.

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
