# proof-j2-1231: J2 far-Sim switch proofs (queue written, NOT RUN)

Queue `tools/harness/queues/proof-j2-1231-ea.json`: 8 jobs (8 game starts), from existing far-Sim jobs, plus per-switch `logRequire` lines. New repro `far-j2-save-sv` (far-take-teen-elder-sv, then save, reload, state read-back). The queue note maps switches to jobs. A missing switch line means that switch is not proven; the job does not PASS (verdict shows FAIL with the regex, not a HOLLOW row).

Proof lines (all from code read, none seen in a new run): see each job's `logRequire`.
- Far take: `farsim: hour .*takes=`, `liveness .* wake(T4|T3)` (floor), `vWakes` (visit T4), `liveaway: brought` (away), `clouded-desim: far state .* save-keep=True kept=[1-9]`, `npc-homes=True listed=[1-9]`, `desimreturn: state on=1 .*removed= back=`.
- `clouded-desim: state .* tied-lots=.*:[1-9]`, `farsceneyard: cast`, `farschoolbus: start`, `farwalk: made`, `farsceneact: shown row=ln-`.

## State 2026-12-31 (current; NOT RUN)
One job `j2-all` (timeoutMin 70), repro `far-j2-all-sv`, 135 steps (116 + FarSimBuffs and FarSimSearch block at the end, copied from `far-buffs-bp` 0,2-12 and `farsim-search` 4-10; no start step, the driver already runs). Run time unmeasured, about 50 min (estimate).

Checks: test-audit `--at write` exit 0; queue.ts, fixes-require, verdict (`--self-test`, new logReport case), repro-wiring (`--self-check`) and repro-order-check exit 0. `selftest-all` and gate-check not run.

RecordSkip rule removed: the forbid came from the 12-05 clouded collect-all queues (3418553f8c), when record skip was
default off; it ships ON since 1047b05f0a (12-24). No J2 check needs it off; this job runs the shipped build with all
features ON.

## Next
1. selftest-all and gate-check before the run.

## Lease, group, packs rows
- kFarSceneLease, kFarSceneGroup: repro `farsim-live-lease-group-sv` (Sunset Valley) forces them: `FarSceneLeaseCheck` "arm", `live_tour`, "lease expect fixed", "group expect fixed" (steps 13-30). Not yet in the J2 job.
- kFarScenePacks (`ln-` rows): repro `farscenepacks-latenight-bp` (Bridgeport.world, `FarSceneActCheck` "expect row ln-bar", "expect released ln-dancefloor"). Needs a second world, so it cannot go into this Sunset Valley job.

## Still open
- kFarSimNraas is not covered (needs NRaas installed).
- Not checked: that repros written for older builds pass with switches ON by default; that `kept=` is reached (takes must be held at save time); that adults and held placeholders are available for the FarSim block in a new Sunset Valley game.
