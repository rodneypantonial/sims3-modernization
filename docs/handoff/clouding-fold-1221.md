# Clouding fold 1221 handoff

Worktree `.claude/worktrees/merge-clouding-fold-1221`, branch `merge/clouding-fold-1221` from master c24905ed40. Merge of `dev/bugfix/cl-recloud-keepnear-1220` (62a7acf9a2, contains cl-venues-hhaway afa103a59e and the whole clouding line, 2792 commits, merge base 8acb72f16b) IN PROGRESS: all 13 conflicts resolved and staged, NOT committed.

## Why not committed
pre-commit (tools/githooks/hook.ts) has no merge exemption and scans every line the merge adds vs master. Fixed by sed so far: `Users/someone` -> `Users/user` (queues), `C:\Users\user` -> `Users\user`, one email. Still refused: false positives `/home-<word>` in PLAN.md and docs/handoff/*.md (cand-1212e-ea-1213, clouded-mutation-catchup-objtime-1209, far-sim-1212d-merge-1213, fold-1208z-1211*, fold-rc1219-1217, merge-clouded-cost-1208*, rc1219-travel-saves, recloud-trigger-1211) and native/ts3native/build-rsv1211*.log. Reword them (e.g. `home/state` -> `home-state`), run `node tools/githooks/hook.ts pre-commit` until clean, then commit. Do not use --no-verify.

## Conflict resolutions made
pr3-news.ts, propagate.ts, public-strip.json, selftest-inputs.json (regenerate later): master side. docs/1024, docs/index.md, ts3probe.py, selftest-all.ts (+ `--no-compile` kept with windowsHide): both. gate-check.ts: master rows + `9 lenovo` row. verdict.ts: clouding BAD_LINE/HOLLOW lines + master `stale?` and SOFT IGNORED. chain.ts: both (triage hook + attend; duplicate lintHide copy remains, remove it, hide-spawns.ts owns it). cloudedcensus/run.ts: theirs + windowsHide. Doc number clash: theirs 409-player-options-live-census renamed 1045-player-options-live-census (refs fixed).

## Branch table (dev shas; none merged yet beyond keepnear)
| branch | sha | what | last verdict | include |
|---|---|---|---|---|
| cl-venues-hhaway-1220 | afa103a59e | venue sweeps hhAway, base of keepnear | none PASS recorded | yes (in keepnear) |
| cl-recloud-keepnear-1220 | 62a7acf9a2 | hhaway fix | Alienware lane | yes, merging now |
| collide-rest-fix-1220 | 0b92a27975 | collide-rest fix (e978ba0bc1) | rerun5 running on game | yes |
| rc1219d-fpidle-1219 | 333f922b36 (6d84d8ee06 in afa) | FpIdle live again | Lenovo PASS via fpidle-rerun2 | yes (already in line) |
| ea-fpidle-rerun2-1220 | f4911a25f3 | fpidle rerun lane | PASS | yes |
| worldquit-reset3-1220 | b697c4a8d1 | world-quit reset | PASS (EA) | yes |
| recskip-reconcile2-1220 / recskip-pagein-mark-1220 | cc217e5821 / 5e264429bb | RecordSkip | PASS 3/3 | yes |
| far-claims-tied-wake-1221 | 7c00603539 (Lenovo local 203c6529e not pushed) | claims-tied wake | rerun11 HOLLOW | yes, behind switch, flag |
| gap2-faraway12-1221 | 5f0c005920 | recloud_free rotate | rerun12 HOLLOW | yes, flag |
| gap2-rerun7-1220 | 8238487cf7 | festival season keep, detach/hide-spawns | rerun10 HOLLOW | yes, flag |
| savematrix-slot4-1220 | 2761790914 | EP-venue re-cloud after save (WIP commits) | 1221h HOLLOW | decide; save path, rule review |
| cancel-first-tied-arm-1221 | 7476bc8656 | cancel-first tied arm (WIP) | rerun1 FAIL both arms | recommend NO |
Lenovo branches share base 834bfa1531 (gap B/gap2/gapa2 trunk, 184 commits over f255df74c4); merging one brings the trunk. Excluded: test-only (timestatue7 4833a33c6, clouding-gap-tests*), design docs.

## Next
1. Fix hits, commit; `node tools/agent-merge.cjs finish` not needed for dev refs.
2. Merge in order: collide-rest-fix, ea-fpidle-rerun2, recskip-reconcile2, recskip-pagein-mark, worldquit-reset3, far-claims-tied-wake, gap2-faraway12, gap2-rerun7, savematrix-slot4 (maybe). Check docs number dups (`ls docs | sed -E 's/^([0-9]+).*/\1/' | sort | uniq -d`, pre-existing: 04 1006 110 113 125), counters/registry/builds.json.
3. Build asi/ini/ts3fixes/ts3agent into game-copy set, builds.ts register/check, repin queues, gate-check each input, rule-reviewer, `TS3_SELFTEST_FULL=1 node tools/selftest-all.ts --full`, mutants.
4. FF master only when `track.ts status` shows no job and no chain: right now chain-collide-rest-rerun5-1221 and job sv-save-epvenue-pending-slot run from the collide-rest worktree. Then `push dev master:master`, never pub.
5. feature/clouding-all-on-1221 (agent aeafb731df7899833, e42d64992f on c24905ed40) must be redone on the new master.
6. One PR #3 comment via ts3-poster with dup-check (newest Alienware comment 7907578738).
Main checkout has uncommitted tracked changes (docs/ai-usage.md, builds.json, ledger, reservations, registry.md); not mine.
