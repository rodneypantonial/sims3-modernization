# Clouding switched-off tests: L1 (2026-12-31)

- Branch `test/clouding-off-1231` (from `merge/clouding-final-1231` 8958879b72), worktree with `game-copy` junction. Not pushed.
- Queue `tools/harness/queues/clouding-off-l1-1231-ea.json`, repro `clouded-catchup-generic-all-sv`, pins `clouding-off-l1-1231-ea169`. About 16 min (test plan estimate, inferred).
- Checks (after the audit fixes): preflight 48 ok 0 warn, dry run rc 0, test-audit --at write rc 0, queue-wiring, repro-wiring (34), repro-loop, fixes-require self-checks PASS.
- Not run: game, gate, selftest-all.
- Unproven: junkpile, dishwasher, terrarium can be bought and placed on this install (else hollow); a LizardAnole fits the terrarium (else pet=0, hollow); the lot dishwasher handle and pet survive the re-cloud (else FAIL at the end read). `catchupplace` hand-arms dishwasher and terrarium, so a PASS does not prove EA's own producer alarm is carried or the exact caps.
- Better producer test ops and unrun repros are on `dev/test/clouded-four-on-1229` (needs a rebuilt package; not used here).
- Next: gate, then run the queue (Lenovo). L2 to L6 and A1 to A6 are not started.

## Audit fixes (2026-12-31): compiled, not run. DO NOT run before the gate

- Findings 1 and 3: queue and repro use `armed=ea`, `catchupalarms:junkpile`, `catchuppage-repick`, JunkPile :2+ with a third hour 4 / 12 pair; the re-cloud log check captures the `page lot=` line.
- Findings 4 and 5: `catchupend:dishwasher|terrariumdirt` (running=0; pet and dirty), checked before the re-cloud (hollow) and after the page-in (FAIL); terrarium stocked as DebugImmediateStock; both test alarms at 8 h. Dishwasher and terrarium are now required, clothesline and chocolate are best effort.
- The end reads alone do not prove the switch: an alarm EA fires by itself also clears the dishwasher. The `mechanisms=` logRequire lines carry that.

## Set build (done 2026-12-31)

- `clouding-off-l1-1231-ea169`, lineage `clouding-off-l1`: ts3fixes built from a42ca7a144 (d4ffd3e19598, no compile fix needed); asi 0019829502ca, ini 97fee2168f79, agent 5861cf75edf7 are the clfinal1231c-ea169 files. Pinned in the queue.
- Left: gate with `--base 8958879b72`, then the queue run.
