# 169. Hitch repros: many events per run

One repro per real hitch cause, built so a 10-min run in a real test save (Baseline-BP-Spring) gives >= 10 events per arm: the triggering state is set up directly and re-created each loop, the path is fired directly (no waiting for sim time), the fix switch flips between firings ABBA through `patches`, and the arm is written in each step's note (pattern of `bp-overwatch-ab-loop`). A 5-min correctness job per repro proves the firing counted and the hitch lines name the expected task. Other causes (routing, main thread) get their own sections.

Tags: [verified] = code read or self-check; [inferred] = to confirm in game. **Nothing here has been run in game.**

## Script causes

### Repros

| Repro (`-loop` 10 min, `-check` 5 min) | State set up each loop | Fired by | Off arm (game's path) | On arm (switch) |
|---|---|---|---|---|
| `hitch-stuckcheck-*` | `strand_many {count: 8}` (new agent command): 8 townies on unroutable spots of 8 different lots (their current or home lot; never the world lot or the active lot), re-stranded every loop (the previous round reset them) | `Ts3Fixes.Fixes.StuckCheckNow(0, 3)` (new): every actor's `RunStuckCheckHelper` armed due in 1 sim-minute, all in one alarm tick | EA check in the global alarm: stranded Sims fail all 10 plans | `stuckcheckasync` + `stuckchecknear` together (one Sim per tick in `StuckCheckDrain`, nearest point first) |
| `hitch-easpread-lots-*` | the save's lots (object walk); dirt cleaned by the first firing is not re-made [inferred: the walk dominates] | `EaSpreadNow("lots")` (existing): the real callback from a 1-sim-minute global alarm | one-tick venue cleanup | `easpreadlots` |
| `hitch-easpread-pets-*` | a fresh stray cat per firing (built, then disposed; works with full pools) | `EaSpreadNow("petbuild")` | one-tick build in the alarm | `easpreadpets` |
| `hitch-easpread-decay-*` | the save's relationships (one extra decay day per firing; the loaded save is never saved) | `EaSpreadNow("decay")` | one-tick `DecayAll` | `easpreaddecay` |
| `hitch-errortrap-*` | the save's world objects and inventories | `ErrorTrapSpreadNow("hook")` (existing): ErrorTrap's inventory check now, in a fresh task, path picked by the switch | ErrorTrap's own one-tick check | `errortrapspread` |

Loop timing: 75 s lead-in (the load minute is excluded), `set_speed normal`, then 20 firings off,on,on,off x5 about 24-27 s apart (arm 1 s, setup 3 s where present, fire + wait 20-23 s): **10 firings per arm**, ~555-615 s after the window start. The stuck-check loop is the tightest (~595 s with `strand_many` time); its later firings may fall after the profiler's window end [inferred], so read its count from the step log. Check variants: 8 firings, no lead-in, ~2-3.5 min.

### Why not the clock (stuck check)

`test_env {hour}` jumps with `SimClock.AddOneHour` in a loop inside one agent call [verified, `HarnessHandlers.cs`], so a jump to the next day's 2:57 skips 24 h of alarms that then fall due together: midnight decay, pet pool, Overwatch's nightly alarm, hourly alarms [inferred]. The real 3 AM arming also places each Sim's check 20-60 sim-minutes after 3:00, so one loop would be ~40 sim-minutes of scattered checks mixed with every other daily alarm. `StuckCheckNow` builds the same helper the game's private `CreateAlarm` builds (Sim id, position now, attempt) through its private constructor and puts its private `Execute` on the same kind of global alarm [verified, decompiled `LotManager.RunStuckCheckHelper`]; only the delay differs (1 sim-minute, or `1 + random(spread)` with `spreadMinutes > 0`). `Execute` -> `RunStuckCheck` goes through our hook, so the switches pick the path. `attempt 3` is the final round: all points fail -> the game's reset, no re-armed alarm left behind to fire in a later step's window. Overwatch's own nightly Stuck Check is not in this loop: `OverwatchSpreadNow("StuckCheck", 0)` fires it alone and `bp-overwatch-ab-loop` covers the whole nightly alarm.

### ErrorTrap re-trigger limit

`ErrorTrapSpreadNow` re-runs the inventory check, ~3/4 of the load-up tick (12 of 16 stall samples, docs/146 §1). The dereference controllers' `PreProcess` (the other 4 of 16) **cannot be re-run in one load**: their reference lists are filled only by the game's load callbacks and cleared after the scan (docs/146 §3). Step 1 (role/recovery/outfit/lot checks) had 0 of 16 samples and is left out. Both arms run inside our trigger's one-shot task, so the hitch name is `ErrorTrapSpreadNow` on both; the off arm is the long one.

### Isolation

- The venue cleanup arms every Sim's stuck check 20-60 sim-minutes later on both paths; the lots, pets, decay and ErrorTrap jobs keep `stuckcheckasync` on for the whole run, so those checks run as `StuckCheckDrain`, not in the world lot task the off arm is read by.
- Repro steps are labelled by agent command in `hitch-ab.ts --scenario` (`reflect_call`); the arm of each window is the step order (notes in `<tag>-repro.jsonl`).

### Pass rules: `tools/harness/queues/repro-check.json` (5 min each, settings of `tool-check.json`, asi.0330)

- **Firing counted** (`profile.fixesRequire`, on-arm counters for the 4 on firings): stuck `stuckcheckasync_run>=4,stuckchecknear_checks>=4`; lots `easpread_lots_passes>=4,easpread_lots_stopped==0`; pets `easpread_pets_moved>=4`; decay `easpread_decay_passes>=4,easpread_decay_threw==0`; ErrorTrap `etspread_passes>=4,etspread_theirs>=4,etspread_failed==0`.
- **Expected task in hitch lines** (`profile.hitchTasks`, new): `<regex>[@<ms>]>=N` = at least N hitch lines with a docs/166 task run matching the regex and taking >= ms (`tools/harness/hitch-tasks.ts`, self-check PASS; `profile-world.ts --hitch-tasks`, `queue.ts profile.hitchTasks`). Off arm only (the fix's point is that the on arm does not hitch): EA paths `Core\.(World)?Lot$@100>=2` (stuck check `@50`), ErrorTrap `ErrorTrapSpreadNow@100>=2`. The ms floor keeps the world lot task's ordinary slow runs (155 kept runs in the 2026-10-22 captures) from passing the rule.
- [inferred, I-169-1] `AlarmManager.Global` alarms run inside the world lot's task, named `ScriptProxy>Sims3.Gameplay.Core.WorldLot` (docs/134 §8 has the stuck-check alarm in `Lot.Simulate -> AlarmManager.Simulate`); the regex also takes `...Core.Lot`. A FAIL with the counters passing = the name is wrong, read the hitch lines.
- [inferred, I-169-2] With `[RouteAsync] FallbackAsync=1` (tool-check ini) the stuck check's failed plans in the alarm are foreign-task plans: the world lot task may sleep inside the alarm while the worker plans (docs/134 §8), so the off arm can show several shorter world lot runs instead of one long one; hence `@50`.

Measurement queue `tools/harness/queues/script-hitch-loops.json` (10 min each, clean night): the same jobs with `-loop` repros, counters `>=10`, task rule `>=5`. Read `hitch-ab.ts --scenario <tag>` and `--causes`.

### Built

- `mods/ts3fixes/src/HitchTriggers.cs`: `Fixes.StuckCheckNow(int spreadMinutes, int attempt)` (test entry point, no switch). ts3fixes built; selftests easpread, errortrapspread, overwatchspread, nostart, slicequeue PASS (StuckCheckNow is reflection over game types only; first exercised by the check job).
- `mods/ts3agent/src/plugin/Handlers/HitchReproHandlers.cs`: `strand_many {count?, tries?}`; agent built.
- `tools/harness/hitch-tasks.ts`, `--hitch-tasks` / `profile.hitchTasks`; `queue.ts --self-check` ok, both queues dry-run ok.
- Repros `hitch-{stuckcheck,easpread-lots,easpread-pets,easpread-decay,errortrap}-{loop,check}` in `tools/harness/repros.json`.

Game runs: 5 check jobs (~10 min each with load) then 5 loop jobs (~15 min each, clean night). Ledger §266.
