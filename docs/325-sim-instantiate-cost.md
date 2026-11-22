# 325. Sim instantiation cost by part (2026-11-22)

Input for the far-Sim model (docs/324, feature/far-sim-model-1122): far Sims get removed and re-instantiated through a spread
queue with a per-frame ms budget. This probe measures what one instantiation and one removal cost on the sim thread, split by
part, so the budget can be set from numbers and the biggest part can be judged for off-thread work. Measurement only.

Branch `feature/inst-probe-1122`; ts3native `0.36.299-iprobe1` (master m1122 + `[InstProbe] Enabled`); ts3fixes `instprobe`
(`InstProbe.cs`, pure math in `InstProbeCore.cs`); counters 1530-1535; ledger §577.

## 1. What was built

- **Switches.** ts3native `[InstProbe] Enabled=0` (default off). 1 = ts3fixes `instprobe` is on from game start, so the world
  load's own instantiations are timed (asked once through GetOption2 q 15, the HouseholdToo channel; an older ts3native answers
  0). The ts3fixes switch `instprobe` (patches, default off) turns it on later in a session instead. Read-back lines:
  `OK   inst probe (docs/325): [InstProbe] Enabled=1, ...` (native) and `ts3fixes: instprobe: on (docs/325), native [InstProbe]
  Enabled 1, switch instprobe ...` (managed, from the frame task).
- **What it times** [verified, decompiled]: every `SimDescription` instantiate overload ends in
  `Instantiate(Vector3, ResourceKey, bool, bool)`; `Instantiate(Lot, ResourceKey)` (shell / elevator door spot, lot corners) and
  `InstantiateOffScreen(Lot, ResourceKey)` (random lot spot) pick a position first. Wrapper hooks, each calling EA with the same
  arguments and returning its result:

  | part | hook | meaning |
  |---|---|---|
  | total | outermost of the three entries | wall time, includes the age-up wait's sleeps |
  | busy | total - ageup | sim-thread work of the call |
  | spot | Lot entry - Instantiate(Vector3) | spot search (Lot paths only) |
  | ageup | `AgingState.PreInstantiateSim` | deferred age-up outfit build; sleeps until the SimBuilderTask is done |
  | create | `GlobalFunctions.CreateObjectWithOverrides` (the record's first) | object creation as a whole |
  | oncreation | `Sim.OnCreation` | managers, autonomy, motives, interaction queue, buffs, traits |
  | onstartup | `Sim.OnStartup` | components, interactions, alarms, SimUpdate task, outfit check |
  | native | create - oncreation - onstartup | engine object, rig and model setup [inferred I-577-1] |
  | footprint | `SimRoutingComponent.EnableDynamicFootprint` + `ForceUpdateDynamicFootprint` | routing registration |
  | initobj | `Sim.AddInitialObjects` | starting inventory |
  | rest | Instantiate(Vector3) - ageup - create - footprint - initobj | skills, occult, kSimInstantiated listeners, health |
  | f0 / f1 / f1x | frame task | the sim frame the call ended in, the next frame, f1 over the session median frame |
  | destroy | `Sim.Destroy` | removal |
  | startuponly | `Sim.OnStartup` outside any instantiation | Sims loaded from the save |

  Records are per sim-thread task (the age-up wait sleeps, so another task's instantiation can run inside it). A part hook does
  nothing unless its own task has an open record (one int test otherwise). PieMenuSimHead / CAS preview Sims (subclasses of
  Sim) are skipped.
- **Output** (ts3native.log via the UserDiag channel, all with prefix `ts3fixes: instprobe:`, written only by the frame task,
  never inside a timed call): one `inst #N <phase> scope <household|selected|npc|unknown> age .. species .. outfits N lot
  <kind>:<id> path <pos|lot|offscreen> t <ms> total .. busy .. spot .. ageup .. create .. (native .. oncreation .. onstartup ..)
  footprint .. initobj .. rest .. f0 .. f1 .. base .. yielded <0|1> ms` line per instantiation (cap 4000), `destroy` and
  `startuponly` lines, and `summary <why> <phase> <part> n N p50 X p95 Y max Z ms` lines every 5 min and on
  `Ts3Fixes.Fixes.InstProbeSummary(why)` (reflect_call), ending with a `summary <why> totals:` line (events, destroys,
  startuponly, lines dropped, errors, samples dropped, native ini, switch). Percentiles are nearest-rank over every sample
  (20,000 per phase and part).
- **Phases.** `load` before and up to 2 min after a world load, `steady` after that, or a label the harness sets with
  `Ts3Fixes.Fixes.InstProbeMark(label)` (`visitor`, `travel`; "" = automatic).
- **Household.** Measurement only: no Sim, lot or save change, so household, selected and unknown-scope Sims are untouched by
  construction; scope is only a column. Results for controlled Sims equal vanilla.
- **Unbounded worlds.** No world-size constant; samples are per event, not per lot or cell. On a streamed world the same lines
  give the per-instantiation cost of a region load.
- **Self-test.** `node tools/selftest/instprobe/run.ts` (nearest-rank p50 / p95 / max, frame median, the part split never
  below 0, phase naming with TickCount wrap, the summary line format the queue reads, the sample cap). Native selftest asserts
  q 15 follows the ini value.

## 2. Queue `inst-probe-1122` (NOT RUN)

Written while a game chain ran (sim-budget-m1122), so not launched. Bin state apex (Apex + RTX Remix bridge via
`tools/turbo-compat.ts` snapshot -> state apex -> restore), release defaults + `[InstProbe] Enabled=1`,
`[UserDiag] LinesPerPrefix=8000` (the default 400 per prefix would cut the load's lines), no samplers, no shadow, rewind off.

| job | world | min | steps |
|---|---|---|---|
| bp-instprobe-smoke | BP | 3 | repro `inst-probe-smoke`: spawn_sims 3, remove_sims, summary (stops the queue on fail) |
| bp-instprobe | BP | 10 | repro `inst-probe-session`: load (from game start), ~2 min natural play (steady), visitor: spawn_sims 10 + remove_sims (destroy rows), travel: the active Sim visits the farthest community lot, natural play, summary |
| ip-instprobe | IP | 10 | same |
| sv-instprobe | SV | 10 | same |

Both repros first set the switch `instprobe` on through `patches` (cleanup turns it off), so they also work with the ini at 0
(no load rows then). Pass per job: version + both read-back lines, >= 1 full inst line and destroy line, the summary totals line with events > 0,
destroys > 0, errors 0 (also the last repro step's mustMatch), Apex + bridge lines, 0 script errors. Dry-run clean.

Run (from the worktree, between chains): `node tools/harness/queue.ts tools/harness/queues/inst-probe-1122.json --no-smoke`.

## 3. Results

Not run yet. Fill from each job's summary lines: per world, `load` vs `steady` / `visitor` / `travel`, p50 / p95 / max of
busy, native, oncreation, onstartup, footprint, initobj, rest, f1x and destroy.

How to read them for docs/324:
- **Per-frame budget.** The spread queue instantiates one Sim per frame while `busy p95 + f1x p95` fits the budget; set the
  budget to the steady `busy p95` (rounded up to whole ms) so one far Sim per frame never makes a frame longer than one p95
  instantiation, and let a frame skip when the last one went over (max).
- **Off-thread candidate.** The largest of native / oncreation / onstartup / rest by p50 x count. The engine part (native:
  object, rig, model) is the only one that is not script; script parts touch shared managed state (managers, alarms,
  listeners) and stay on the sim thread under the project's offload rules. The age-up outfit build already runs off the sim
  thread (the call sleeps, `busy` excludes it).
