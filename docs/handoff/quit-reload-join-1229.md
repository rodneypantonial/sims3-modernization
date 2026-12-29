
## Old queues archived (2026-12-29)

11 old queues moved to `tools/harness/queues/archive/`; drafts for `boatroutenull` and `deadrefperlot` in `queues/drafts/` wait for the EA build of merge/clouding-final-1229. Both quit-reload-join EA queues dry-run exit 0. Gate not rerun.

## 12-30 reload-ea triage (fail agent)
- quit-ea passed. reload-ea FAILs were harness: iniBase rc3 had [Clouded] Born=0; Frida inject fails on EA. No crash.
- Next: run tools/harness/queues/quit-reload-join-1229-reload-ea-rerun3-1230.json (rerun1 and the first reload-ea queue are archived).
- Open: job 3 logged no "compaction: verdict" line after the save; cause not checked.
