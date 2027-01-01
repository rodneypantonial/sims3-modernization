# release-queuefix-0101 (2027-01-01)

- release-1: job release-matrix-bp-trip-ea now has a regexCases entry for every log regex. Remaining: ini pin (final repin).
- reload-world-1229-ea: runner already read mustMatchRetryS; repro-loop.ts STEP_KEYS lacked it. Dry-run passes (J/P warnings only).
- clouding-recskip-gates-rerun1-1224: gateBranch merge/release-candidate-0101 (as the queues pinning the same pwsmoke0101 set). Final repin rewrites it.
- proof-shopstock-1231-ea, clouded-frozen-requeue-contract-r7-0101, clouding-savematrix-frozen-requeue-quiet-town-1231: already in tools/harness/final-repin-1231.js (Q); it replaces all their pins. No edit. Their pin commits are ancestors of 584a8488b4.
