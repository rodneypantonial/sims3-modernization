# Clouding switched-off tests: L1 (2026-12-31)

- Branch `test/clouding-off-1231` (from `merge/clouding-final-1231` 8958879b72), worktree with `game-copy` junction. Not pushed.
- Queue `tools/harness/queues/clouding-off-l1-1231-ea.json`, repro `clouded-catchup-generic-all-sv`, pins `clfinal1231c-ea169`. About 16 min (test plan estimate, inferred).
- Checks: preflight 47 ok, test-audit (write) rc 0, dry run rc 0, queue and repro wiring selftests ok, repro-loop and fixes-require self-checks PASS, regexCases 47 + 35 ok.
- Not run: game, gate, selftest-all.
- Unproven: sunflower or tiberium and terrariumdirt can be bought and placed on this install (else hollow); the junk pile cannot with this package (debug-only catalog). `catchupplace` arms its own test alarm, so a PASS does not prove EA's own producer alarm is carried or the exact caps.
- Better producer test ops and unrun repros are on `dev/test/clouded-four-on-1229` (needs a rebuilt package; not used here).
- Next: run the queue (Lenovo). L2 to L6 and A1 to A6 are not started.
