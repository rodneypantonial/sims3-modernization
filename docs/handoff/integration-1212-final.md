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

## Third agent (2026-12-12, stopped at context cap)
- f543cb73f: `ts3fixes.package.integration-1212-on` (sha 978cba5c6452, tuning a664b53e7db8; build-fixes.ts `--on kCloudedHbSailLive=true --tag integration-1212-on`, lineage integration, builds check OK). 33 queues repinned (`repin.ts --include-pinned`); the two 1208z queues: `^diag: world load #1, .* ts3native <ver>` match line moved by hand (repin.ts moves only line-start read-backs: tool bug, not fixed). `clouded-1208v-rerun1-1210-1208x3`: job rv-saveload needs Saves/Baseline-Rivervue.sims3, gone everywhere (Saves, game-copy/saves, D:\Sims3-backup) -> 29-x3rest runs the queue with `?--only=` (other 10 jobs). `queue.ts --dry-run` 33/33 rc 0 (TS3_AUDIT_EXIT=0).
- Backlog scripts (probe-out, not in git; originals in scratchpad hold-bak/): all 17 (not 31-stairnear) W=merge-integration-1212, SET/SET0/BASE/AG/AGENT/PINS -> integration-1212 (hbsail: `-on` fixes), 29 docked_pass uses `$WA/tools/harness/verdict.ts`; `bash -n` ok; script pins = queue pins.
- RUNNING: `TS3_SELFTEST_PRIORITY=1 node tools/selftest-all.ts --timing` started on f543cb73f (node pid 39568, log scratchpad `st-int1212.log`). This handoff commit lands during it: if the stamp refuses the docs-only HEAD, rerun once.
- Left: (a) selftest result + fixes; (b) `gate-check.ts --branch merge/integration-1212 --base master --full-timing`; (c) audit V lines: 254 regex-cases (47 unique keys, 13 queues) + 98 wait-progress (repro files, not queues). Script `.claude/rc-apply.mjs` (+ rc-lib.json from other queues' entries, rc-corpus.json real log lines, hand lines built from the C# formats) adds queue-level regexCases, but it rewrites the whole JSON (JSON.stringify churn): change it to a text insert before use. It also fixes 2 real pattern bugs in clouded-season-settings-1212c: `mechanisms=(S*,)?Plant...` lost its backslash (`(\\S*,)?`), and `seasonlog=[2-9] ` refuses real `seasonlog=10` (-> `([2-9]|[1-9][0-9]+)`). One key still has no lines: `clouded-catchup: state lot=0x... fruit-off-harvest=0 .* fires=0 born=False .* on=True` in 1212c (real line in rc-corpus/rc-extra). (d) P top 5 + uncovered features (pin:Vehicle, reason:tomb room or apartment shell, venue:kHangout); (e) push.

## Fourth agent (2026-12-12)
- Third agent's full `--timing` run (f543cb73f): 603 PASS, 11 FAIL. Fixed by a sub-agent, 10 of 11 (5d55d6c40..10e7030c5): realism rows, directsim regexCases, agent names + proven-fixes set, 7 fix-repro exemptions, cloudedindex window, **CL_IC_VERSION 16 + guarded CloudedIc.LodDist / TakeRequest** (41c9f788d, C# + native), farcareer / savecomplete / cloudedcensus shapes adapted to direct-sim-save code, registry rows 6485-6497 restored. Builds rc 0 (fixes, agent, native in scratchpad).
- **Set integration-1212 is stale**: game-copy/*.integration-1212 was built from 48bb7d16a, before 41c9f788d (icall wrappers, version 16). Rebuild asi/ini/ts3fixes(+`-on`)/ts3agent from HEAD and register a new set with `--lineage integration` (auto-repin) before the backlog runs.
- **Open: queue-wiring-selftest** FAIL: bugfix/desimsave-1211 (0712ed9c2) `rewindBlock` in queue-rewind.ts keeps any repro with `load_save` out of rewind groups, so fold-smoke Final jobs never group and the reload-guard mutation test has nothing to check. Needs a decision which rule wins.
- 5345f364b: regexCases for all 48 V keys (+2 season-settings regex fixes), inserted lines only. Dry-run of the 33 queues, default TS3_AUDIT_EXIT: 2 rc 0, 31 rc 2, **all from rule 22 wait-progress only** (88 V lines, 80 repros, mostly `#1 game_state (maxS 330)`): list `integration-1212-wait-progress.tsv`. Cause: master bug, `tools/harness/audit/lint-repro.ts:37` pushes the wait-progress finding directly instead of through `finding()` (env.ts), so PROMOTE_AT never turns it into P. Not fixed here (master code); repro progress guards for 80 repros not added (too big): needs a lane or the master fix.
- repin.ts inline read-backs: `bugfix/repin-inline-1212` @8b41aa923 on dev (self-test ok, mutants 8/8 killed), ready for the harness merger.
- x3rest: 29-x3rest runs clouded-1208v-rerun1-1210-1208x3 with `--only` (rv-saveload skipped: Baseline-Rivervue.sims3 gone, not recreated).
