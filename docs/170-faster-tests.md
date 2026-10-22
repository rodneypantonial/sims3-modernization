# 170. Faster tests

Rodney 2026-10-22: cut test time. Other sections of this doc come from other agents; this file was created with §3 only.

## 3. Adaptive waits per firing

Built and self-checked; **no game run yet**. Loop repros used fixed waits after each firing (`waitS` 20-45 s), sized for the slowest arm. A firing now ends when its effect is done.

**Step format** (`tools/harness/repro-loop.ts`, any step, plain or loop body):

- `waitUntil`: one condition, a list (all must hold), or `{on: ..., off: ...}` picked by the arm in the step note (`fire off #3`). Conditions:
  - `{counter: name | [names], rises?: n, of?: name, slack?: n}`: ts3fixes counters (agent `patches`, summed for a list) rose by at least `n` (default 1) since just before the step. With `of`, the rise must also reach `rise(of) - slack` while `rise(of) > 0`: a sliced pass has caught up with what was queued.
  - `{quiet: ms, iterMs?: 100}`: no sim iteration of `iterMs` or more for `ms`. The runner sends back-to-back agent `ping`s (50 ms apart). The mailbox answers once per sim tick on the sim thread (`Mailbox.Poll`), so a ping's round trip spans the iteration in progress [verified by reading `Mailbox.cs`; live check I-170-31]. No new native counter is needed. Quiet counts from the step's return, so `minS` must cover any alarm delay.
  - `{taskDone: name}`: the stutter profiler's task records through `io.taskDone`. The API is there, but profile-world does not wire it yet and no repro uses it.
- `maxS` (cap, required) and `minS` (floor). The step ends at the first poll where every condition holds and `minS` has passed (`signal`), or at `maxS` (`cap`).
- `between: "normal" | "fast"`: the step's wait runs at ultra, then this speed is set again. This is only for setup between firings whose effect does not depend on wall time, never for a firing. No current repro uses it. The route repros already run at ultra throughout. The hitch repros fire at normal speed, and their between-firing steps (`patches` 1 s, `strand_many` 3 s) are fixed agent-side waits, not sim time, so ultra would save nothing.

**Wrong-arm risk:** the next firing starts only after the signal or the cap, never earlier. Each adaptive step logs `firing #n done after X s (signal|cap) [note]`. A capped step's effect may run into the next firing: the loop's stop line adds `N steps capped`, and `hitch-ab.ts --scenario` lists every capped step per run so its window can be checked. `maxS` is the old `waitS` everywhere, so a capped firing takes no longer than before. `waitS` stays in each step as the fixed wait for runners that ignore `waitUntil`.

**Step-level API:** `runStep(step, io, read?)` reads counters, runs the step, waits, and returns `{r, secs, why, rises}`. `runLoop` uses it, so `bp-overwatch-ab-loop2` (loop form) gets adaptive waits now. **Hand-written repros (all the others below) need one line in `profile-world.ts`** (owned by another agent's open change): replace `await reproStep(s); if (s.waitS) await sleep(s.waitS * 1000);` with `await runStep(s, { ag, step: reproStep, sleep, now: Date.now, halted: () => stopped || Date.now() >= at(secs) });`. Until that lands they keep their fixed `waitS`. Their windows stay at `--minutes` until they move to `loop` form with a stop rule (docs/168 §6); only then does the shorter firing shorten the job.

**Signals per repro** (counters verified by reading `mods/ts3fixes/src`; times [inferred] from 1 sim-minute ≈ 1 s at normal speed (I-170-32), docs/147 tick counts and the docs/169 loop notes):

| repro | firing step | signal off / on | old s per firing | new s per firing (est.) |
|---|---|---|---|---|
| `hitch-stuckcheck-loop`, `-check` | `StuckCheckNow(0, 3)` | quiet 3 s / `stuckcheckasync_run + _dropped` caught up with `_queued`, + quiet 3 s; minS 4, maxS 20 | 24 (arm 1 + strand 3 + 20) | ~9-11 |
| `hitch-easpread-lots-*` | `EaSpreadNow("lots")` | quiet 3 s / `easpread_lots_passes` or `_stopped` +1; minS 4, maxS 23 | 24 | ~5-6 |
| `hitch-easpread-pets-*` | `EaSpreadNow("pets")` | quiet 3 s on both arms (with full pools ours adds no counter); minS 4, maxS 23 | 24 | ~5-6 |
| `hitch-easpread-decay-*` | `EaSpreadNow("decay")` | quiet 3 s / `easpread_decay_passes` or `_finished_early` +1; minS 4, maxS 23 | 24 | ~5-6 |
| `hitch-errortrap-*` | `ErrorTrapSpreadNow` | `etspread_passes + etspread_theirs` +1 on both arms; minS 2, maxS 23 | 24 | ~3-7 |
| `bp-overwatch-ab-loop`, `-loop2` | `OverwatchSpreadNow("all", 1)` | `owspread_theirs` +1 and quiet 2 s / `owspread_types_run` caught up with `_scheduled` minus 1 (the inventory type counts in `_inv_passes`, or not at all with its setting off); minS 3, maxS 45 | 46 | off ~4-5, on ~23-25 (22 types 1 sim-minute apart) |
| `route-stuckcheck-reset-loop` | `stuck_check_fire` | stuckcheckasync caught up + quiet 4 s (both arms; the job turns `stuckcheckasync` on); minS 4, maxS 28 | 31 | ~12-15 |
| `route-queuefull-replan-loop` | `build_mode off` "exit on/off #n" only | quiet 3 s; minS 3, maxS 10. The home leg stays fixed: its Sims walk through doors, and their replans must not reach the next arm | ~40 per loop | ~33-35 |
| `route-nopath-crowd-loop` | `crowd_unreachable` | quiet 4 s; minS 6, maxS 18 (home leg fixed) | 32 | ~20-24 |
| `route-sv-seacheck-freeze` | `stuck_check_fire` | stuckcheckasync caught up + quiet 4 s; minS 4, maxS 30 (walk to the sea lot stays 40 s fixed) | ~72 | ~50-55 |

The 20-firing hitch loops drop from ~480 s of firings to ~100-220 s. In loop form with a stop rule, a 10-per-arm job would end at ~3-5 min after the lead-in instead of 10 min.

**Known limits:** quiet cannot tell "done" from "between slices" for a pass that is sliced into ticks under `iterMs`, so sliced on-arm passes use a counter as well. In Overwatch, if `CleanupInventory` holds the last slot and its setting is on, the on-arm firing ends one type (~1 s) early. Exceptions in the stuck-check drain count twice (`run` and `dropped`), so a firing can end that many checks early. `quiet` pings add ~20 agent calls per second on the sim thread while a firing waits (I-170-34).

**Checks [verified]:** `node tools/harness/repro-loop.ts` uses a fake game with a clock, counters as functions of time, and slow iterations that hold a ping until they end. It covers the counter signal, the minS floor, the cap and its log line, `of` with and without `slack`, `of` with nothing queued, counter lists, quiet with slow iterations above and below `iterMs`, combined conditions, on/off by note arm, a missing arm, `between` speed calls, `taskDone` with and without `io.taskDone`, loop capped counts in the stop line, validation, and all 178 adaptive steps in `repros.json`. Also run: the old loop fixtures unchanged, `hitch-ab.ts --self-check` (`cappedSteps`), `queue.ts --self-check`, and `queue.ts overwatch-loop2.json --dry-run`. Not checked in game: ledger §273.
