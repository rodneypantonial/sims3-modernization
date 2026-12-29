# cvl rerun7 (2026-12-30, branch bugfix/cvl-make-pick-r2-1230)

- Done: cvl-make-pick-1230 merged with master 6465db8bd5 and setspeed-retry 03ee5b6595; build `cvl-make-pick-r2-1230`; queue `clouded-visited-lots-1228a-rerun7-20261230` (NOT RUN, dry run ok).
- Suites on d7e59bbbaf: selftest-all 238 PASS (TIMING deferred), native selftest ok; waitinglocals, hookbodies, oldframes PASS by hand.
- Gate on d7e59bbbaf: FAIL, row build+queues only. Older queues on the branch are refused: fix-missing (e33f6c2e92) and pending-ledger rows. rerun7 is not among them.
- Open: decide for those older queues (archive the superseded ones, or a pinReason each as frozen-requeue r2 did in 4e4adf8b04; 1228b must not be repinned). This doc commit needs a new selftest stamp before the next gate run.
