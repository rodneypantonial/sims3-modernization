# Page writer release branch: handoff (2027-01-01)

Branch `merge/pagewriter-release-0101` (C:\ts3wt\pw-join-0101). The writer's default stays off. No selftest-all, gate or game run.

## Joined
- `a3ae9e825e`: page writer join, pw-tests, pw-slices.
- `bugfix/pw-native-seal-0101` (7a268f2767): native page seal cut into slices. The `PwBegin` source check in `tools/selftest/pwnatbodies/run.ts` now allows only an `&& !(...)` exclusion after `PwOn()` and requires the guarded block to follow.
- `merge/release-candidate-0101` (2f075ac980): test branches, queue pins, repros.json fixes.
- `bugfix/selftest-unlisted-pure-0101` (1894eeb1a1): `recloud/gap.ts`, `recloud/lotids.ts` listed, two hang limits marked.
- The other five unlisted tools: `pw-keeplist.ts` (`--check`, skipped with `--ci`: it reads the unmerged offline compare commits) and `selftest/pagewriter/adapter.ts` are now wired; `pw-page-compare.ts`, `pw-repack.ts`, `selftest/pagewriter/stuck.ts` are in `NO_SELF_CHECK`.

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
