# Re-cloud slot candidate recloud-slot-cand-1219: handoff (2026-12-19 night)

Branch `bugfix/recloud-slot-cand-1219` = dev `bugfix/clouding-recloud-slot-1219` @7c7d899711 (on rc1219d 1990709c5c) + one builds.json commit. Worktree `.claude/worktrees/recloud-slot-cand-1219` (game-copy junction: unlink before removing).

## Ownership
Branch is ours (Alienware lane, same git author as the rest). PR #3 newest comments (7866774384, 7866905999): Lenovo builds nothing with it; our comment says the fix "still needs its first real result in game". Head did not move since 7c7d899711. Combined candidate with this fix exists only as WIP `dev/test/clouding-gap2-rerun-1219` (not ours to duplicate).

## Review verdict: fix sound [read in code]
Answers kept per op string (JobAnswers); each queue (EvrStep, ScStep, Cb2FeedStep, HlStep, StRcStep, RtStep) reads its own op's answer; second pass yields to a due venue lot (max 60 s); time behind another job given back (max 60 s). No RcOut/RecloudDecide refusal touched: household/selected/unknown exemptions unchanged. No new switch; clouding feature stays ON. Only managed code. Known, older, not fixed: second save clears sScQueue not sScRunning.

## Builds (ts3fixes compiled once, same bytes both editions; no assemblies-ea169 on this machine, TS3_REF_DIR build failed, so no separate EA compile)
ts3fixes sha256 6babd8452af71b54a071a7c97995e15fc394e747d60cc1cb316d01c32aea3f8b. Names `{ts3fixes.package,ts3native.asi,ts3native.ini,ts3agent.package}.recloud-slot-cand-1219-{steam167,ea169}` in game-copy and builds.json (lineage integration / integration-ea; asi/ini/agent = rc1219d bytes). NOT run `builds.ts register` (auto-repin touches queues): do that only with the merger's OK.

## Left to do
1. Forced repro: the slot-collision repro is in dev `bugfix/clouding-gap2-recloud-1219` (commits 282e3e32f0 value_mark in repro.ts + fixes-require valueWindowStep, 42d9265899 repro "queues one ep-venue lot and two second-pass lots while paused, twice, needs 9580 to rise"). Plain cherry-pick conflicts (repro.ts, repros.json, reprostep/run.ts); repros.json does not round-trip through JSON.stringify, so edit entries as text. Take only the repro.ts hunk (value_mark/value_check -> valueWindowStep, valueMarks Map, hollow FAIL line), the reprostep asserts, and the changed repro entry. Control arm: rc1219d pins, forbid `ep-venue recloud lot=.* answer lost to` absent in fixed arm, present in control.
2. Queue: repro (control + fixed) and venue sweeps rerun on new pins (`clouded-sweep-*-v2`, cl-night venue queues), `gateBranch` this branch; dry-run, `test-audit.ts`.
3. `node tools/selftest-all.ts` (incremental) and gate-check, after v0.3.6 gates.
4. Arm only the short repro behind the last cl-night chain (`chain.ts start <name> --after ...`), v0.3.6 first (docs/handoff/night-queue-1219.md in main checkout). Never `chain.ts stop` a waiting chain. Armed chains run from C:/ts3wt/preview-clouding-1219: untouched.
5. Not pushed, nothing posted. No background processes of mine alive.
