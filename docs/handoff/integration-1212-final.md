# integration-1212 final fold: handoff (2026-12-12, second agent)

Branch `merge/integration-1212`, worktree `.claude/worktrees/merge-integration-1212`. Real 3-way merges only (diff3, rerere off).

## Done
| Commit | What |
|---|---|
| 6d0fcad90 | native version `0.36.346-int1212`; integ-b compiled: native build.cmd + native selftest ok, ts3fixes + ts3agent ok, 134 changed .ts `node --check` ok, registry check 0 problems, 7 targeted selftests PASS |
| b61c7107b | merge dev master @29b0de4a9 (merge/harness-1212): chain.ts / queue.ts / cleanup.ts / selftest-all.ts resolved 3-way (see commit body); docs/370 master §78 renumbered to §222 (refs fixed); selftest-all `--failed` no-stamp case pinned to `--base HEAD` (on a fold branch 1514 changed files picked proctree) |
| 0041ba211 | world-coverage config: TipJar -> `clouded-busker-tipjar-bp`, DragonValleyEgg -> `clouded-sweep-dv` (egg_state); 72 lane self-checks were in no class -> `tools/selftest-pure.txt` (static suggestClass: 55 PURE, 7 SLOW, 10 TIMING) |
| 48bb7d16a | world-coverage worldKey: store rows' `Rivervue_0x00000000.nhd` = Riverview; baseline: 11 worlds, 79 features, cover 2, **3 uncovered** (pin:Vehicle, reason:tomb room or apartment shell, venue:kHangout: store worlds only, none swept) |
| (this) | set `integration-1212` in builds.json |

## Set integration-1212 (game-copy/*.integration-1212, built from clean 48bb7d16a)
- ts3native.asi sha 7a3f389a9ee2, version 0.36.346-int1212; ts3native.ini d160b148b3ff; ts3fixes.package 16a62d358ced (tuning 3d45e25bd6c8, tag integration-1212); ts3agent.package c07232acafaa. `builds.ts check` ok for all four (ini/agent rows added by hand: `builds.ts add` takes only asi/ts3fixes).
- `builds.ts register integration-1212 --lineage integration`: lineage stamped; auto-repin repinned NOTHING (no older set has a lineage).
- No `-on` tuning variant built yet: held queues pinning `<set>-on` (e.g. hbsail) get the plain package from repin.ts unless a variant `ts3fixes.package.integration-1212-on` is built with the same `--on` tunings (check the old variant's builds.json row).

## Repin of held backlog queues (manual, NOT written yet)
- Dry-run done (`repin.ts integration-1212 --queues <q> --dry-run --include-pinned`, 34 queues of the 18 .hold scripts, log scratchpad `repin-dry.log`): **28 OK**, 3 FAIL, 1 not found here (rc-v034, skip below). FAIL: clouded-1208z-movieset-diag-1212b and clouded-1208z-harness-rerun1-1212f (checkRegexCases: fix their regexCases match/noMatch lines by hand, then dry-run); clouded-hbsail-live-1211 (plain ts3fixes.package.integration-1212 has a logRequire'd switch off: build `ts3fixes.package.integration-1212-on` with the old `clouded-hbsail-live-1211m-on` --on tunings, register, rerun). Nothing written yet.
- Then write (`repin.ts ... --include-pinned` without --dry-run), edit each `.hold` script: `W=.claude/worktrees/merge-integration-1212`, SET/SET0=integration-1212 (29-hb-sailing-live: old worktree clouded-hbsail-live-1211 gone), queue names unchanged; folder pins (`game-copy/<dir>/ts3native.asi`) are skipped by the pin audit: check by hand. `queue.ts <file> --dry-run` each.
- Skip: `rc-v034-1211c-final-rerun1-1211` (31-stairnear-rerun1) belongs to unmerged `bugfix/stairnear-repro-1211` (its repro / agent build not in this fold).

## Left
1. Finish the repin above (+ `-on` variant if needed).
2. ONE `TS3_SELFTEST_PRIORITY=1 node tools/selftest-all.ts --timing` on the clean tree, fix honestly.
3. `gate-check.ts --branch merge/integration-1212 --base master --full-timing`.
4. `node tools/harness/test-audit.ts` over the held queues: counts + top violations, fix real ones.
5. Push. Do not merge to master, do not arm the backlog.
