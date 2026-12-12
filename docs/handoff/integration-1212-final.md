# integration-1212 final fold: handoff (2026-12-12)

Branch `merge/integration-1212`, worktree `.claude/worktrees/merge-integration-1212`. Stopped at the context cap after all sub-folds merged.

## Done (all real 3-way, `rerere.enabled=false`)
| Commit | Input | Notes |
|---|---|---|
| a3bf1d968 | merge/integ-d-1212 @c957881aa (reserve-ids) | clean |
| 89d303238 | merge/integ-e-1212 @dff64fa7a (deferred-catchup) | lane's Fixes.cs / ts3native.cpp changes checked present in the result |
| 0863a165b | merge/integ-f-1212 @8bbd01069 (liveness-g) | repros.json sweep-* block moved back last (interaction-sweep-report self-check ok) |
| (hbdock) | bugfix/hbdock-wait-secondpass-1212 @a202a9c13 | |
| c41f3e845 | bugfix/verdict-chainpath-1212 @d7a5113a2 | one verdict.ts code line, both self-test cases; `verdict.ts --self-test` ok |
| 49c2f8988 | merge/integ-c-1212 @d27d730ab | native build.cmd + native selftest PASSED on this commit |
| 4e1717855 | merge/integ-b-1212 @132878f93 (incl. query lane 213f63fc9) | criss-cross; CL_IC_VERSION 15; NOT compiled yet |

Nothing left out. Resolution notes are in each merge commit body.

## Tools (scratchpad `C:\Users\rodne\AppData\Local\Temp\claude\s\232753893578\scratchpad`)
- `jmerge.cjs <file> name|id` (now keeps builds.json one-row-per-line format; `JMB=<base>` for criss-cross merges)
- `sweeplast.cjs tools/harness/repros.json`, `pick.cjs` (diff3 hunk o/t/ot), `show.cjs`, `hdiff.cjs`, `union2.cjs`, `dupcheck.cjs`, `impcheck.cjs`
- `impcheck` false positive: `queue.ts extraLog` (multi-name `export const`).

## Next steps (from the brief, none started)
1. Compile on 4e1717855: native (`native/ts3native/build.cmd <outdir>`; call it by absolute path from a .cmd wrapper), `node tools/setup/build-fixes.ts`, `node tools/harness/build-agent.ts`. Watch `CloudedSaveBarrier.cs` (`carried` / `sims1` / `SmmCost` from both sides) and `clouded.cpp` ClDeferWrite (malloc cap CL_MAX * 96).
2. `node --check` + import check of changed .ts (27 files clean before integ-b); `node tools/registry.ts check`; tuning-defaults check; `selftest-all --only` householdexempt, keepidentity, cloudedcarry, csldeferredcatchup, liveness, livecensus, directsave.
3. Wait for merge/harness-1212 on dev master, merge master in, then world-coverage TipJar / DV-egg placeholders, set build + `builds.ts register integration-1212 --lineage integration`, one `TS3_SELFTEST_PRIORITY=1 node tools/selftest-all.ts --timing`, gate-check `--full-timing`, test-audit, push.
4. The native version line is still `0.36.345-rh1212`: bump it for the integration set.

No background runs alive.
