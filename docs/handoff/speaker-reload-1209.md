# Handoff: speaker reload fix (2026-12-09, paused at a usage cut)

Branch `bugfix/speaker-reload-fix-1209` (worktree `../s3m-spkreload`), commit 80ed7ccb8: code, selftest, docs/370 §170,
docs/51 §740, PLAN, registry (counters 6100-6103). selftest-all: 491 PASS, 0 FAIL, 2 TIMEOUT. Rerun: cloudedidentity PASS.
kitbench fails the same way on the base branch (a PowerShell CommandNotFoundException on this machine), so the fix did not cause it.

## Not done (in order)
1. Steam build registration: `build/ts3fixes-on-kSpeakerReloadFix.package` is built, and a copy is at
   `game-copy/ts3fixes.package.speaker-reload-1209`. `tools/builds.ts add <file> --kind ts3fixes` refuses: for ts3fixes use
   `add - --kind ts3fixes --sha256 <h>` (see the tool's usage). Rebuild at the final commit first.
2. EA port: worktree `../s3m-ea-spkreload` (branch `bugfix/ea-speaker-reload-1209` off dev `bugfix/ea-master-repush-1209`
   504dd173c, game-copy junction made; unlink the junction before removing the worktree). Fetch dev first, because another agent
   pushes harness cherry-picks there. Cherry-pick 80ed7ccb8 (Instantiator.cs / build-fixes.ts contexts differ, so a 3-way merge is needed).
3. EA builds (TS3_REF_DIR=game-copy/assemblies-ea169), set `clouded-1208l-ea169-sp-fix3c`:
   - ts3fixes `-fix3c` = fix3b on-list + `kSpeakerReloadFix`. Get the on-list with a diff of the fix3b `tuning` against TUNING_XML; all
     values are bools, and it starts `kCloudedBorn,kCloudedVacant,...,kCloudedCensus`.
   - ts3fixes `-fix3c-vanilla` = release defaults + `kSpeakerReloadFix`.
   - ts3fixes `-fix3c-vanilla-off` = release defaults, from the same commit.
   - asi / ini / ts3agent `fix3c` = the fix3b bytes.
   - Run refs-resolve-check against 1.69, then register in builds.json.
4. Queue: move `docs/handoff/speaker-reload-1209-ea-queue.draft.json` to `tools/harness/queues/ss-speaker-reload-1209-ea.json`
   (reuses repro `masterpush-vanilla-reload-ss-ea`; arm on needs `n=k fxm=k` twice; arm off needs `fxm=0` after the reload). Then
   dry-run with TS3_MACHINE=ea-laptop TS3_LAUNCH=ea.
5. EA docs §170.4 (already written) and the readiness numbers on the EA branch; run selftest-all and the native selftest; commit;
   push both branches.
6. Change ledger: `node tools/harness/crash-ledger.ts snapshot --note "speaker reload fix"` on the EA machine.
