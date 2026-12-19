# Public preview/clouding-1219: handoff (2026-12-19, NOT pushed)

Local branch `preview-src/clouding-1219` = 1990709c5c + 473731de55 (Egypt v2, ProSports) + bugfix/clouding-gap-tests-1219 (Twinbrook, Isla Paradiso, Oasis Landing). Both merges were textually clean; no file under `mods` or `native` differs from 1990709c5c. The merged tree has no selftest or gate.

Open, in order:

1. Strip: the `publish-public.ts sync --branch-only` dry run stops at step 5: `tools/selftest-pure.txt`, rule `repro-gif.ts TIMING` matches nothing. More stale rules may follow. `tools/public-strip.json` here also lacks the `selftest-scope-guard` path allowance (bf1f0b79cb). The privacy scan and `selftest-all --ci` were not reached.
2. Packages: in a clean export both queues exit 2. Missing in `game-copy/`: `ts3native.asi`, `ts3native.ini`, `ts3fixes.package`, `ts3agent.package`, each `.rc1219d-fold-1219-steam167`. These were the only preflight problems listed for Egypt (4 files + the folder); the three keep jobs list 13 (12 + the folder). Not tested: building the four from the public tree and placing them under those names. Needs a written recipe or builds sent to the tester.
3. ProSports: dry run not done.
4. Then: publisher dry run to the end, scan of the exact commit, `--yes` push, check on GitHub. Public main was b32674d3fd before this work.
