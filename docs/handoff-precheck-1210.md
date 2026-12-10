# Handoff precheck-1210 (WIP commit)

Built: tools/harness/precheck.ts (needs checkers, PreGuard, self-check), queue.ts (needs key, offline N/A row, in-game preGuard, failStop exempt), verdict.ts, triage-pack.ts, preflight.ts, repro.ts (preNeed), clouded-sweep.ts (precheck lines), 9 queues given needs, docs/400.
Open at stop: selftest-all and the 43 dry-runs (clouded 1208r/1209 queues) were still running; results in the TEMP dir (selftest-all.txt, dry-*.txt). Rerun: node tools/selftest-all.ts; node tools/harness/queue.ts <queue> --dry-run.
Passed alone: precheck, verdict, triage-pack, clouded-sweep, queue --self-check.
