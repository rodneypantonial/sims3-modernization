# release-audit rules (2026-12-31), handoff

Done: items 7, 10, 16, 22, 27, 32 and the busy-resend rule, in tools/harness/audit/lint-wait.ts and history.ts
(estimate-note). All J. Selftests pass at 8d724f4ef3 (lint-wait, history, test-audit). Commits b2a000c021..a72ca9e255
before 8d724f4ef3 do not load lint-wait from item 32 on (duplicate const); squash or keep, do not bisect on them.
Not run: selftest-all, mutants.

Left: adjudicate the new hits. Full output of test-audit --at write over the 34 queues: C:/ts3wt/release-audit-rules-1231.out
(exit 2; counts:       9 J busy-resend;     16 J estimate-note;      1 J judge;      7 J off-unsaid;      1 J older-lines;      9 J pending-once;      2 J recloud-refusal;      3 J require-soft;      2 J require-stricter;     27 J save-nowait;      3 P 34;      1 P order;    156 P pending-ledger;      5 P regex-anchor;      6 P repro-sim-wait;     11 P time-limit;     20 V unregistered-pin;      2 V wait-progress;). Nothing adjudicated yet; no queue or repro edited. Check first: whether save_game blocks until
written (save-nowait), whether recloud-instate answers REFUSED busy (busy-resend), and estimate-note (the history
estimate of 4 min is a lump median, so likely a true fault in the estimator, not in the notes).
