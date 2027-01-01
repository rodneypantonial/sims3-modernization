# Page writer release branch: handoff (2027-01-01)

Branch `merge/pagewriter-release-0101` (C:\ts3wt\pw-join-0101). The writer's default stays off. No selftest-all, gate or game run.

## Joined
- `a3ae9e825e`: page writer join, pw-tests, pw-slices.
- `bugfix/pw-native-seal-0101` (7a268f2767): native page seal cut into slices. The `PwBegin` source check in `tools/selftest/pwnatbodies/run.ts` now allows only an `&& !(...)` exclusion after `PwOn()` and requires the guarded block to follow.
- `merge/release-candidate-0101` (2f075ac980): test branches, queue pins, repros.json fixes.
- `bugfix/selftest-unlisted-pure-0101` (1894eeb1a1): `recloud/gap.ts`, `recloud/lotids.ts` listed, two hang limits marked.
- The other five unlisted tools: `pw-keeplist.ts` (`--check`, skipped with `--ci`: it reads the unmerged offline compare commits) and `selftest/pagewriter/adapter.ts` are now wired; `pw-page-compare.ts`, `pw-repack.ts`, `selftest/pagewriter/stuck.ts` are in `NO_SELF_CHECK`.

## Rabbit hole join (2027-01-01)
- `c50b258a72`: bugfix/rabbithole-door-0101 (dec5ec339c), no conflict. Door NPC holds no unseen lot, award jig no longer refuses a lot, a Sim on a clouded lot no longer delays its return (all clouded lots).
- `caa561a5cf`: test/rabbithole-jobs-0101 (a94d9bda40). repros.json: rhcloud-inside-day, -eject, -household rows take the jobs steps and the door regexCases. Door log line and its regex match; pw-stuck-save-sv and the sweep block (last) unchanged.
- RabbitHoleCloud stays 0, queue pins OPEN, CL_IC_VERSION 25. No native source changed, so no native build.
- Green on `caa561a5cf`: ts3fixes and ts3agent on EA 1.69 and Steam 1.67; rhcloud, rhinside, rhonlot, rhjig, rhdoor, recloud, recloudwriteslice, pagewriter (run, adapter), pwnative, pwnatbodies, cloudedcensus, householdexempt, keepidentity; fix-repro-check, fixes-require, interaction-sweep-report, final-repin and test-audit self-checks. Logs: `probe-out/checks-0101b/`.
- Not run: selftest-all --full, gate-check, native build and selftest, game runs.

## Missing for the release build
1. `git revert d90f9e16dc`: the candidate took four queues off (rabbithole-cloud-1231-ea, homewake-matrix-1231-ea, retry-refs-1231-steam167, clouding-recskip-count-rerun1-1224) and their chain lines. Not reverted yet on purpose.
2. test/rabbithole-cloud-1230 (d5b1a697a1) has product changes that are not here (rc-0101.md, Open 1). Fold before the final build.
3. homewake-matrix needs a fixes build with `--on kUnloadDesimHomeWake`.
4. Registered set from this head, queue repins, `selftest-all`, gate.
5. Shadow smoke (docs/handoff/pw-smoke-0101.md). `kSealCounted` and `kCloudedOwnPageShadowMs` wait for it.

## Writer ON: places to change
- `mods/ts3fixes/src/Instantiator.cs:1325` `kCloudedOwnPage = false`.
- `tools/setup/build-fixes.ts:523` `<kCloudedOwnPage value="False" />`.
- `tools/selftest/pagewriter/adapter.ts:92` check "ships 0".
- `tools/harness/sets/proven-fixes.txt:712` listed as "default off, not game-proven".
- `PLAN.md:2710` switch table row.
- `docs/data/verified-switches.json`: no entry yet.
- `docs/registry.md`: no mention of the switch found by grep; check whether its counters need a note.

## Also joined and fixed
- `bugfix/selftest-p5b-0101` (12880fcb2a): TestP5b 600 s hang fixed (test only), GetLastError printed at the rows put assert.
- repros.json: `npctrip-*` and `pw-*` entries moved before the sweep block; `pw-stuck-save-sv` lost two regexCases that belong to no step of it.

## Open checks
- Native selftest, Steam: first run stopped at `selftest.cpp:2349` (`SvLock` cannot open a save-test file); rerun passed (`selftest ok`). Cause not investigated, treat as unexplained.
- Native selftest, EA 1.69: first run stopped at the same assert and was NOT rerun.
- `selftest-all.ts --full` (TIMING) and `gate-check.ts` were not part of the last check set.
- Logs: `probe-out/checks-0101/`.

## First batch of review fixes (2027-01-01)
- `57cd41abf8`: bugfix/svlock-selftest-0101 (15cc69232e), native selftest only.
- `809039a787`: bugfix/pw-review-managed-0101 (23a52c209a): NPC cancel table, statics scan budget, trip failure count.
- `584a8488b4`: bugfix/pw-open-detach-0101 (6e6649f5b5): page writer open sliced. No merge conflict. The branch had turned `CloudedPwCheckCore.cs` into CRLF as a whole; the merge commit restores LF (two lines keep their CR, as before).
- Follow-up commit: three `pwcheck` managed mutant anchors follow the new `Gate(..., tasks)` signature.
- Green: ts3fixes and ts3agent on EA 1.69 and Steam 1.67; with mutants pagewriter run.ts and adapter.ts, pwcheck `--mutate --managed` (144 of 144; one "does not build" in the full run passed alone, cause not looked at), recloudtrigger, recloudwriteslice; fix-repro-check, fixes-require. Logs: `probe-out/checks-0101c/`.
- Waits for the second batch, NOT run here: recloud, cloudedcensus, householdexempt, native selftest. Also not run: pwcheck native mutants, selftest-all, gate-check, game runs.
- Second batch (bugfix/rabbithole-reset-household-0101 910b396391, bugfix/pw-seed-slices-0101 6f1508801f, bugfix/pw-review-native-0101 ef847ecbdc): `git merge-tree`, one by one and stacked in that order, shows no conflict. bugfix/ciwalk-household-0101 (Alienware) not checked.
