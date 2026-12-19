# Public preview/clouding-1219: handoff (2026-12-19, NOT pushed)

Local branch `preview-src/clouding-1219` = 1990709c5c + 473731de55 (Egypt v2, ProSports) + bugfix/clouding-gap-tests-1219 (Twinbrook, Isla Paradiso, Oasis Landing). Both merges were textually clean; no file under `mods` or `native` differs from 1990709c5c. The merged tree has no selftest or gate.

Open, in order:

1. Strip: the `publish-public.ts sync --branch-only` dry run stops at step 5: `tools/selftest-pure.txt`, rule `repro-gif.ts TIMING` matches nothing. More stale rules may follow. `tools/public-strip.json` here also lacks the `selftest-scope-guard` path allowance (bf1f0b79cb). The privacy scan and `selftest-all --ci` were not reached.
2. Packages: in a clean export both queues exit 2. Missing in `game-copy/`: `ts3native.asi`, `ts3native.ini`, `ts3fixes.package`, `ts3agent.package`, each `.rc1219d-fold-1219-steam167`. These were the only preflight problems listed for Egypt (4 files + the folder); the three keep jobs list 13 (12 + the folder). Not tested: building the four from the public tree and placing them under those names. Needs a written recipe or builds sent to the tester.
3. ProSports: dry run not done.
4. Then: publisher dry run to the end, scan of the exact commit, `--yes` push, check on GitHub. Public main was b32674d3fd before this work.

## Added request: baseline doc (NOT started)

One doc in `docs/` (repo naming, plus the `docs/index.md` line), linked in the go message. In the first push, unless it delays that by more than about 20 minutes; then as one normal follow-up commit, no force. Same strip and privacy check. Scripts over verdict files, queue result records and PR #3 comments, no raw game logs; name the source of each result. Plain words, tables. "No record found" where there is none.

1. Baseline: local candidate and matching public commit, game version and setup (Steam 1.67, EA 1.69, Apex + bridge), package names with hashes.
2. Game tests on clouding builds per world/job: "Steam test machine" / "EA test machine" (no machine or personal names), exact build, result, date. PASS, FAIL, HOLLOW, VOID kept apart and explained in one line each; HOLLOW never counts as passed. Mark results from builds older than the candidate (Riverview and Sunset Valley on EA are such) and say whether a later change touches them, or "not checked".
3. Code checks: selftest counts and gate result of the candidate. Handoff notes say 136 PASS, 0 FAIL (incremental) and gate PASS; `probe-out/gate/bugfix__rc1219d-queues-1219.json` names 1990709c5c with fullTiming false. Check the counts in `probe-out/selftest/`.
4. Not tested yet: the offered jobs, worlds without a result, EA 1.69 gaps.
5. Known open problems, with the recloud-slot bug and the results its fix makes obsolete.
6. Incremental testing: the incremental selftest selects code checks (give the command); game jobs are picked by judgment of what a change touches. Rule: after a change only affected jobs are rerun, the other results stay valid.
