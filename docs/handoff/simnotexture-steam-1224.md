# simnotexture-steam-1224: handoff

Done: ifdefs removed (eafix.cpp, eafix-test.h), ini lines moved to ts3native.ini, EA_ADD entry dropped (EA inis differ from before by one comment line), docs 67 §34b / 68 / 273, changelog, PLAN, repro ea-sim-no-texture, queue tools/harness/queues/simnotexture-steam-1224.json. Retail rows for all 8 addresses exist in ts3addr-retail167.h.

Open:
1. DONE: Steam, retail and EA compile OK, native selftest passed (build.cmd, rc=0). Asi files in native/ts3native/out-sn, out-sn-retail, out-sn-ea (rerun: %TEMP%\sn-build.cmd).
2. DONE: game-copy/ts3native.{asi,ini}.simnotexture-1224 parked and in builds.json (lineage simnotexture-1224). EA ini key=value lines unchanged; Steam SimNoTexture=1, Atlas=0, Repro=0.
3. DONE: queue dry-run rc=0 (added "rewind": "auto"; the repro watch was kind "log", which repro.ts runs as a stuck check that would fail: now "none"). Not run, no gate-check. Start from inside the worktree: `TS3_PROPAGATE=0 node tools/harness/chain.ts start simnotexture-1224 <absolute path of the queue file>`, only after gate-check passes and `track.ts status` shows the game slot free
4. Reading the off arm: the row is CRASH and the queue exits non-zero (expectFail does not cover crashes). It passes only if the crash report shows an AV read of 0x14 at 0x5EBE31. Any other address, or a PASS row, is a failure.
5. repros.json: the ea-sim-no-texture entry was moved before the sweep-* block (that block must stay last; interaction-sweep-report self-check).

The worktree has a game-copy junction: remove the worktree only with tools/worktree-clean.ts.

## Gate-check on e3fba73427: GATE FAIL, chain NOT started
Game slot was free at that check. Next steps, in order:
1. build+queues row: docs/data/builds.json needs a row whose name contains `simnotexture-steam-1224` (`<kind>.<lane>-<mmdd>`); the rows added are `ts3native.{asi,ini}.simnotexture-1224`. Rename the set (both rows, both game-copy files, the queue's asi/iniBase and lineage) or add the rows the gate expects; rerun the queue dry-run.
2. selftest row: no stamp for the committed tree. After the last file change, commit, then run `node tools/selftest-all.ts` (about 10 min).
3. From the main checkout: `node tools/harness/gate-check.ts --branch bugfix/simnotexture-steam-1224`. On GATE PASS and a free slot (`track.ts status`), start the chain as in step 3 above.
Other warnings seen (not failing): no review file (ts3-rule-reviewer before the fold), household/also-changed/side rows.
Last `--failed` selftest run: 273 PASS, 0 FAIL, 0 TIMEOUT (before the commit). No background runs of this lane are left.
