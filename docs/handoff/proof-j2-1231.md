# proof-j2-1231: J2 far-Sim switch proofs (queue written, NOT RUN)

Queue `tools/harness/queues/proof-j2-1231-ea.json`: 8 jobs (8 game starts), from existing far-Sim jobs, plus per-switch `logRequire` lines. New repro `far-j2-save-sv` (far-take-teen-elder-sv, then save, reload, state read-back). The queue note maps switches to jobs. A missing logRequire line FAILs the job; a missing logReport line does not stop a PASS, so PASS proves only the hard checks (list below).

Proof lines (all from code read, none seen in a new run): see each job's `logRequire`.
- Far take: `farsim: hour .*takes=`, `liveness .* wake(T4|T3)` (floor), `vWakes` (visit T4), `liveaway: brought` (away), `clouded-desim: far state .* save-keep=True kept=[1-9]`, `npc-homes=True listed=[1-9]`, `desimreturn: state on=1 .*removed= back=`.
- `clouded-desim: state .* tied-lots=.*:[1-9]`, `farsceneyard: cast`, `farschoolbus: start`, `farwalk: made`, `farsceneact: shown row=ln-`.

## State 2026-12-31 (current; NOT RUN)
Dry run green (3 of 3 jobs; 3 preflight WARN rows, 0 FAIL). Three jobs, three game starts, all on the shipped build with every feature ON (minutes are estimates, not measured):

| job | repro | steps | est min | timeoutMin |
|---|---|---|---|---|
| `j2-all` | `far-j2-all-sv` (116 + FarSimBuffs and FarSimSearch block) | 135 | 50 | 75 |
| `j2-lease` | `farsim-live-lease-group-sv` (own game start: inside j2-all over 60 min) | 33 | 45 | 90 |
| `j2-packs` | `farscenepacks-latenight-bp` (Bridgeport) | 34 | 35 | 70 |

Checks: test-audit `--at write` exit 0; queue.ts, fixes-require, verdict (`--self-test`, new logReport case), repro-wiring (`--self-check`) and repro-order-check exit 0. `selftest-all` and gate-check not run.

RecordSkip rule removed: the forbid came from the 12-05 clouded collect-all queues (3418553f8c), when record skip was
default off; it ships ON since 1047b05f0a (12-24). No J2 check needs it off; this job runs the shipped build with all
features ON.

## Audit fixes (after 6b5fb1f985)
j2-all 159 steps, timeoutMin 100 (table above is older): away-on=0 reset and far-away-sv forced re-clouds before away-arm; HOLLOW preconditions (take, held at save, tied setup, rebuild, scene cast); effect checks hard. Lease: feed 1800 s, scene/friend gates, timeoutMin 90. Packs: row "tried" gates, feed 1800 s.

PROVES (hard checks): kFarTakeTeenElder, kUnloadDesimFarSave, kFarSimFloor, visit draw, kFarSimAway, kFarScene shown, claims/tied, kFarRebuildUnseen, kFarSceneYard, kFarSchoolBus, kFarWalk, kFarSimBuffs, kFarSimSearch, kFarSceneLease, kFarSceneGroup, kFarScenePacks (ln-bar, ln-dancefloor).
ONLY REPORTS: act rows in j2-all (only asked=), home wake, story/NRaas, kFarViewCars.

## Next
1. Selftest stopped at --max-hours 1 (exit 3): 353 PASS, 0 FAIL, 534 of 887 not finished (list: probe-out/proof-j2-1231-miss.txt, gitignored). Run those (at most 3 side by side, longer limit) or `node tools/selftest-all.ts` with a higher --max-hours; it predates these edits.
2. Then gate-check (not run: no selftest stamp).
3. Then `cmd /c rmdir C:\\ts3wt\\proof-j2-1231\\game-copy` (junction link only; kept because the tests and dry run read it).
After the fixes: fix-repro-check, test-audit write and start, dry run all exit 0. No run of this lane is still alive.

## Lease, group, packs rows
kFarSceneLease, kFarSceneGroup (job `j2-lease`) and kFarScenePacks (job `j2-packs`) are now required lines.

## Still open
- kFarSimNraas is not covered (needs NRaas installed).
- Not checked: that repros written for older builds pass with switches ON by default; that `kept=` is reached (takes must be held at save time); that adults and held placeholders are available for the FarSim block in a new Sunset Valley game.
