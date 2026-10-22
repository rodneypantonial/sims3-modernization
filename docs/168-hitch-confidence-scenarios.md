# 168. Hitch confidence, natural vs forced play, scenario costs and profiler cost

What a hitch or freeze A/B can and cannot show, how often players see freezes in plain play, what each common player action costs on its own, and what the measurement itself costs. Tools and queues are built and dry-run; **no game run yet**.

Tags: [verified] = self-check fixture or existing captures; [inferred] = to confirm in game.

## 1. Confidence in pair results (`hitch-ab.ts`)

`node tools/harness/hitch-ab.ts <tags>` now prints a **Confidence** table under the pair table, and `--pool` prints one under its row:

- Events: iterations >= 300 / 500 / 1000 / 2000 ms (real only, docs/161 §6) and **visible freezes** (real publish gaps from `<tag>-<secs>-freezes.jsonl`, the same rules as `freeze-report.ts`: `exclusion()` with the longest iteration inside, else the row's reason) when every run of the pair has a freezes file.
- Per arm: count, rate per 10 min (pool: per hour and per 10 min) with the **exact Poisson (Garwood) 95% interval** over the arm's real minutes.
- On vs off: **difference** per 10 min with a Wald 95% interval, and **rate ratio on/off** with the exact conditional (Clopper-Pearson) 95% interval. Counts and minutes are pooled over the pair's runs (both orders: the two `--ab` runs; two loads: `-off-N` + `-on-N`, plus all two-load pairs of one base pooled).
- **Verdict rule:** fewer than `MIN_EVENTS = 10` events in both arms together = `not enough events`, not read. Otherwise `fewer with on` when the ratio's upper bound is < 1, `more with on` when its lower bound is > 1, else `no clear difference`. Why 10: below it the exact ratio interval spans 1 for every split except the most lopsided ones (3 vs 7 gives 0.07-1.9), so a "result" there is one or two hitches moving.
- [inferred] Slow iterations cluster (one stall re-plans several Sims; a burst of TaskObjects work spans iterations), so a Poisson interval is somewhat too narrow. The both-orders pair agreeing is the practical check; an overdispersion test on natural-play per-minute counts is ledger I-168-1.
- An `it/s` column is added to every run row (iterations per real second).

Self-check fixtures [verified]: Garwood k=0 -> [0, 3.689], k=10 -> [4.795, 18.39], k=2000 without overflow; Clopper-Pearson 5/10 -> [0.187, 0.813]; 2 vs 20 events in 100 min = `fewer with on`, 3 vs 4 = `not enough events (7 < 10)`, 30 vs 33 = `no clear difference`, 40 vs 10 = `more with on`; freeze split (render-paced gap out, gap with a 350 ms iteration in); scenario labels. On the existing 2026-10-21 `clean-night-0.2.0` pairs every row reads `not enough events` (2-4 events >= 300 ms per pair).

### Runs needed (`hitch-ab.ts --power [--reduction 0.3] [--arm-min 3.5]`)

Two-sided 5%, power 80%, normal approximation on the log rate ratio, from the docs/161 §2 real-only baseline; one 10 min `--ab` run (slice 2) gives ~3.5 real min per arm, a both-orders pair = 2 runs.

| World / set | >= 100 ms (per 10 min -> runs, 30% / 50% cut) | >= 300 ms | >= 500 ms | >= 1000 ms |
|---|---|---|---|---|
| BP play | 182.2 -> 3 / 1 | 5.4 -> 80 / 26 | 0.4 -> 1071 / 351 | 0.4 -> 1071 / 351 |
| BP crowd/route-bits | 99.5 -> 5 / 2 | 2.8 -> 153 / 51 | none | none |
| IP play | 529.9 -> 1 / 1 | 20.1 -> 22 / 7 | 2.8 -> 153 / 51 | 0.5 -> 857 / 281 |
| SV play | 86.6 -> 5 / 2 | 1.9 -> 226 / 74 | 0.9 -> 476 / 156 | none |
| SV crowd/route-bits | 83.5 -> 6 / 2 | 9.0 -> 48 / 16 | 2.6 -> 165 / 54 | 2.6 -> 165 / 54 |

Reading [verified, arithmetic on docs/161 rates]: a single both-orders pair (2 runs) can only show a change in the **>= 100 ms** count. A 30% cut of **>= 300 ms** iterations needs ~22 runs in IP and 80 in BP; **>= 1000 ms** freezes are too rare for any A/B in natural play. Consequences: (a) A/B verdicts on long hitches must come from **forced scenarios** (crowds, route-bits, the §3 jobs) where the event rate is high, or from pooling every clean night's off arms against the on arms; (b) a fix aimed at rare multi-second freezes is judged by its mechanism (counter + repro), not by a hitch-count A/B (rare-case-fixes-bundle rule); (c) natural-play rates (§2) are the reporting number, not the test.

## 2. Natural vs forced: `tools/harness/queues/natural-play.json`

Three jobs, 30 min plain play each (BP, IP, SV `Baseline-*-Spring`), no repro, camera untouched, seed 12345, the measurement settings of `freeze-measure.json` (`asi.0329` all-on set, `[Harness] ForegroundRender=1`, `[HitchAttr]`, `RouteJobPhases` + `SyncPlans`, `LogFallbackMs 20` / stack 16, `profile.noSamplers`, frames.csv session kept loaded, per-task attribution on by default). ~35 min per job, ~1 h 50 min, clean night only.

Read per world: `node tools/harness/hitch-ab.ts --pool bp natural-play-<date>-bp` (real minutes, iterations and visible freezes >= 300/500/1000/2000 ms **per hour with 95% CIs**) and `freeze-report.ts <tag>` (FPS, causes). One 30 min job gives ~28 real min. At the docs/161 >= 300 ms rates that is ~56 events in IP (120 per hour, 95% interval about -25%/+30%), ~15 in BP (32 per hour, -44%/+65%) and ~5 in SV (11 per hour, -68%/+133%); >= 1000 ms freezes will mostly read 0-1 per world. Pool nights for tighter numbers.

## 3. Scenario costs: `tools/harness/queues/scenario-hitches.json`

One 10 min hitch-measured repro job per player scenario (Bridgeport, same measurement settings, seed 12345). Each repro (`tools/harness/repros.json`) starts with a 75 s lead-in (`time`), because the load minute is excluded before anything else; then the scenario, then natural play to the end of the window.

| Job / repro | Steps (agent commands; labels in the report) | Note |
|---|---|---|
| `scen-travel` | `travel_home` after `profile.travel france` | the trip out runs before the window on a save-matrix `Matrix-*` copy (never a Baseline); the trip home with its load is the scenario [inferred: the profiler stays attached across the world switch, I-168-4] |
| `scen-lotswitch` | `sim_visit_lot far` / `home` (vehicle), twice | active lot change |
| `scen-buildbuy` | `build_mode` (enter), `enter_live_mode` (exit), `buy_open`, `buy_close`, twice | build exit uses `enter_live_mode` (same `TransitionToLiveMode` as `build_mode on:false`) so enter and exit get separate labels |
| `scen-cas` | `cas_open`, `cas_close`, three times | |
| `scen-edittown` | `reflect_call_async Sims3.Gameplay.GameStates.TransitionToEditTown` (enter), `enter_live_mode` (exit), `set_speed ultra`, three times | no new agent action needed: the static transition runs as a game task; Edit Town pauses the clock [inferred, I-168-3] |
| `scen-save` | `save_game Scenario-Scratch`, twice | scratch name only |

No ts3agent change was needed: every step uses an existing command.

`node tools/harness/hitch-ab.ts --scenario scenario-hitches-<date>` lists, per run and step label, the iterations >= 100 / 300 / 1000 ms, max, total ms and the freezes >= 300 / 1000 ms inside the harness-triggered windows (step, from the end of the previous step or at most 15 s before its return, to 10 s after; `worst-hitches.ts runContext`), plus 0-step iterations >= 1 s (`save/load`), beside the same run's natural >= 300 ms rate. These are the windows the real-only tables exclude; here they are **the scenario's own cost**, labelled, never mixed into natural play. A window ending inside the load minute is the lead-in, not counted. Tried on `freeze-data-2026-10-20` [verified]: `crowd_go`, `go_here`, `test_env guard`, `set_speed` windows listed per run.

## 4. Profiler cost control: `tools/harness/queues/profiler-cost.json`

New switches:

- `tools/frida/stutter-profile.js` `-P {"stages":false}`: iteration boundary, catch-up steps and publish gaps only; no stage, GC, route or task hooks (tasks forced off). Seconds rows, hitch lines (`wallMs`, `steps`, `n`) and `freezes.jsonl` stay complete, so exclusion, counts and freezes work; causes do not (no stage split). `-P {"tasks":false}` (docs/166) stays for tasks alone. Dummy `stutter-tasks-test.py` still PASS after the restructure (task-only path); the `stages:false` path itself is not dummy-tested (it needs the game's hook table) [inferred, I-168-2].
- `profile-world.ts --prof-opts <JSON>` merges fields into the profiler's `-P` (out and hitchMs stay the harness's); queue `profile.profOpts: {...}`.

Queue: four Bridgeport jobs, same save and seed, camera untouched, ABBA: `bp-profcost-off-1` (lean), `-on-1` (full = `freeze-measure.json bp-freeze-still`), `-on-2`, `-off-2` (lean). Lean = `stages:false` + `[HitchAttr] Enabled=0` + `RouteJobPhases Enabled=0, SyncPlans=0`; frames.csv on in both (the frame log is what the FPS number comes from). Read: `hitch-ab.ts profiler-cost-<date>-bp-profcost` (it/s per run, two-load pairs -1 and -2 = both orders, and the pooled pair with CIs) and `freeze-report.ts <tag>` per run (FPS, frames > 50/100 ms, freezes). ~50 min, clean night. Expected [inferred]: lean it/s higher by the stage hooks' cost (~15 Frida hooks per iteration plus ~0.3 us per task run, docs/166 §3); if the gap is > 2% it/s, measurement runs should switch to lean and use full only for cause runs.

## 5. Next and open

- Clean night: `natural-play.json` (1 h 50 min), `scenario-hitches.json` (~1 h 20 min), `profiler-cost.json` (~50 min). Game runs: 13 jobs.
- Ledger §263: I-168-1 (overdispersion), I-168-2 (`stages:false` output complete), I-168-3 (Edit Town via `reflect_call_async`), I-168-4 (profiler across the world switch), I-168-5 (lean vs full cost).
- `freeze-report.ts` still owns FPS and frame stats; `hitch-ab.ts` adds counts, CIs and scenario cost only.
