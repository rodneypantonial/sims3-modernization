# Handoff: MovieSetPiece slot miss (branch `bugfix/movieset-slot-1212` off `merge/integration-1212`)

Cause not proven; docs/370 220.5a has the evidence. Only the diagnostic is written. Stopped at the context cap.

Open, in order:
1. Compile ts3fixes (NOT compiled yet), run the cloudedcensus selftest, PLAN.md line, gate-check.
2. Register with `--lineage movieset-slot-1212 --no-repin`.
3. Write and dry-run a queue with bp-fargate-closed on that build, plus the repro fix from `bugfix/tpgate-unloading-retry-1212`. Not armed.
4. Read `:has=` in the `movieset-unpaired` line, then fix.
