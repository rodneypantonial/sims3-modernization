# simnotexture-steam-1224: handoff (WIP, context cap)

Done: ifdefs removed (eafix.cpp, eafix-test.h), ini lines moved to ts3native.ini, EA_ADD entry dropped (EA inis differ from before by one comment line), docs 67 §34b / 68 / 273, changelog, PLAN, repro ea-sim-no-texture, queue tools/harness/queues/simnotexture-steam-1224.json. Retail rows for all 8 addresses exist in ts3addr-retail167.h.

Open:
1. DONE: Steam, retail and EA compile OK, native selftest passed (build.cmd, rc=0). Asi files in native/ts3native/out-sn, out-sn-retail, out-sn-ea (rerun: %TEMP%\sn-build.cmd).
2. Copy out-sn asi to game-copy/ts3native.asi.simnotexture-1224 and the ini to game-copy/ts3native.ini.simnotexture-1224; `node tools/builds.ts add <file> --name <n> --lineage simnotexture-1224` for both.
3. Queue dry-run (check that run.repro with empty steps is accepted), node tools/selftest-all.ts, gate-check.
4. Off arm reads CRASH by design (no expect-crash key).

The worktree has a game-copy junction: remove the worktree only with tools/worktree-clean.ts.
