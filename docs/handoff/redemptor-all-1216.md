# Handoff: merge/redemptor-all-1216 (2026-12-16)

Goal: one merged, compiled, selftested dev branch for the public main sync (Rodney 12-16), so Dalexlol's PRs can rebase. No publish, no push to the public repo, no tag.

Base `dev/release/v035-final-7` (de041d1da). Merged in order: feature/stack-map-next-1215, redemptor/rcbase-regex-final7-1215 (R4), redemptor/release-flow-1215 (R1), redemptor/household-on-1215 (R6), redemptor/stack-map-hooks-3 (R3; Duet's commits were already in stack-map-next), redemptor/ci-build-1216 (R7).

Skipped (built on the clouding line, files missing in this base: CloudedSliced*.cs, CloudedSaveLoad.cs, CloudedSaveBarrier.cs, tools/harness/lot-check.ts; RecloudCore.cs conflicts): duet/aw32-unit-recloud, duet/aw34-museum-pagein, redemptor/aw29-scriptless, redemptor/aw33-npchome-checks, duet/aw28-save-proof. They go with the clouding merge.

Done:
- stairwaitendhh slots 9530-9532 -> 9549-9551 (`fixes-9549`, reserved with `--at 9549`; 9546-9548 left for R3's AW32/AW34 proposal), kCounterSlots 9552.
- docs/1021 (was docs/handoff/old-hook-bodies-1214.md, `doc-1021`), docs/1022 reserved (`doc-1022`); 1020 is the R1 file.
- tools/public-strip.json holds back .github/workflows/dev-native.yml, tools/ci, tools/ghidra/Facts.java, docs/1022 and their index / selftest-pure lines.
- Builds, no compile errors in R3/R6 code: ts3fixes EA 1.69 and Steam 1.67 (refs-resolve-check 0/0/0/0 on both), ts3agent both editions, ts3native EA 1.69 (portable MSVC). Parked in game-copy as `*.redemptor-all-1216-{ea169,steam167}`. Native sources are unchanged vs the base.

Open (next agent):
1. ts3native Steam (build.cmd + selftest.exe) and retail (build-retail.cmd) were running; park out/ts3native.asi, ini, out-retail asi, out-ea169 asi under game-copy, `builds.ts add` every set file, repin household-on-1215-ea.json to `redemptor-all-1216-ea169` (asi, package, agent).
2. `node tools/selftest-all.ts` on this head; for each FAIL rerun `--only` on de041d1da (known there: routefailflagfix, interaction-sweep-report --self-check, savenames 1/262 under Roslyn). Mutation runs for changed files without a record.
3. ts3-rule-reviewer verdict on de041d1da..HEAD (was running).
4. `node tools/publish-public.ts sync --ref merge/redemptor-all-1216 --message-file <f>` (dry run, no --yes); fix tool faults.
5. AW33 sv-mbx-npchome stays pending (design question), not in this branch.
