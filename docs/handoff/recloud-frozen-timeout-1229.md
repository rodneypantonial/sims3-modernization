# recloud-frozen-timeout-1229: ready for gate (handoff 2026-12-29)

- Duet full selftest on abf8c545aa: no failure from the branch (PR #3 comment 8178129729). No fix needed.
- Merged bugfix/cvl-census-1229 @d8f63093e5 (census queue rerun4, lot-census.ts, builds). One gate covers both; do not run the census from cvl-census-1229.
- ts3agent rebuilt for the `cloudedvisitorclear` switch name: `ts3agent.package.cvl-census-r4-1229` (80e09c8ff069, lineage clouded-lot-visitors), repinned with repin.ts.
- Queue `tools/harness/queues/clouded-census-rerun4-1229.json`: gateBranch is this branch; new smoke job `cvl-census-smoke-1229` (repro `census-bp-smoke`) first, then `cvl-census-mark-1229`.
- The worktree game-copy is now a junction to the main one (old contents in probe-out/game-copy-local).
- Gate: `node <main checkout>/tools/harness/gate-check.ts --branch bugfix/recloud-frozen-timeout-1229 --json`
- Start: `node tools/harness/chain.ts start cvl-census-r4-1229 --stop-on-fail C:/ts3wt/recloud-frozen-timeout:tools/harness/queues/clouded-census-rerun4-1229.json`
- Not run: selftest-all, gate-check, native selftest (no native or mod source change since abf8c545aa), game.
- Background runs left alive: none.

## Save matrix (added 2026-12-29, option (a), no waiver)
- Queue `tools/harness/queues/clouding-savematrix-recloud-frozen-1229.json`: smoke (reload case, est 10 min), then all cases + `--travel` on Baseline-BP-Spring (est 45 min), same r4 pins as the census queue. NOT RUN.
- `test-audit.ts --at gate` on both queues: rc 0 (P flake line only). Dry run rc 0; the four pins match builds.json by hand.
- Harness: save-matrix.ts proofs up to b9c4107903 (without their mods change: the ts3agent here lists no lot residents, so that check is info only) and the extra reload sides in queue.ts. Self-checks ok; selftest-all not run on this head.
- `git diff abf8c545aa HEAD -- mods native` is empty.
- Earlier cvl-census gate rc=1 (cvl-census-1229/probe-out/gate.json): only git warnings and slow dry-run lines, no exception text. Likely killed from outside [inferred].
- Start both: `node tools/harness/chain.ts start cvl-census-r4-1229 --stop-on-fail C:/ts3wt/recloud-frozen-timeout:tools/harness/queues/clouded-census-rerun4-1229.json C:/ts3wt/recloud-frozen-timeout:tools/harness/queues/clouding-savematrix-recloud-frozen-1229.json`
- Open: gate-check; game runs.
