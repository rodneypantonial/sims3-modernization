# 113. Routing watch + Stalker live probe (docs/101 U10, U1, U3)

Written 2026-10-18. Plan and tooling; the game has not been run for this doc. Results go in §6 when the queue has run. Ledger: docs/51 §53 (I-113-1 .. I-113-5).

## 1. What is open and why a live probe

docs/108 §4 left three docs/101 §8 items to tools outside `[ProbeValues]`:

| Item | Question | Why it matters | Needs |
|---|---|---|---|
| U10 | Does anything read route `+0x1F4` besides the two IC writers? | docs/101 §5 calls it a dead replan counter from a static scan; a replacement route may then drop it | a hardware read watchpoint on live routes |
| U1 | Is the `.data`/`.tls` write set of a plan exactly docs/101 §2.2 (no global reached through a register-computed address)? | the G design (docs/101 §3) redirects only the §2.2 items | every memory write inside a plan |
| U3 | Does `0x66AB70` (the only user of the clip scratch `0x1158580`, docs/101 §2.2 #2) run inside plans at all? | #2 is one of the two must-redirect items | block coverage inside a plan |

docs/98 U7 (writers of `X+0x4C`) is not part of this probe: docs/111 reads `X+0x4C` at every in-room entry and on return, which decides it (I-111-5).

All three are observe-only. No ts3native change: a Frida script with hardware watchpoints and Stalker.

## 2. The probe: `tools/frida/watch-stalk.js`

Two phases in one load, never overlapping (a watch hit inside Stalker's code cache would report a cache address, not the reader):

**Watch (first half, default 3 of 6 minutes), U10.**
- Routes come from mid-function hooks right after the two `+0x1F4` increments, where `esi` is the route: `0x7654C1` (after the `add` at `0x7654BA` in `IC_Route_Replan 0x765490`) and `0x765590` (after `0x765589` in `IC_Route_ReplanFromPosition 0x765550`). Both 8-byte prologue checks are against the Steam 1.67 bytes [verified in game-copy], and no branch lands inside the 5 patched bytes (previous study).
- A route is taken only if its first word is the Route vtable `0x10047CC` (slot 0 `0x74B280`); a bad pointer is counted, not followed.
- A timer on the script thread arms up to 4 debug-register slots, one route each, as 4-byte read/write watchpoints on route `+0x1F4` (Frida 17 `Thread.setHardwareWatchpoint`). Debug registers are per thread, so every game thread is armed, and threads that appear later are armed on the next 250 ms tick.
- A watch ends when the route's vtable changes (freed or reused), after 30 s, or at the end of the phase; 40 routes and 5000 hits at most.
- A hit is a `single-step` exception at the instruction after the access. The handler reads DR6 from the saved CONTEXT to find the slot, records the address (module+offset), thread, whether the route's vtable was intact, and 3 backtraces per site, and returns true.
- Race fix found on the dummy: a thread that traps while the script thread is busy (unset, re-arm) waits in the handler and then resumes from the CONTEXT saved at the trap, which still holds the old debug registers. The handler therefore writes the intended Dr0-Dr3/Dr7 for that thread into the saved CONTEXT. Without it, unset watchpoints came back and the dummy died after the script unloaded. Traps from a slot already unset are counted as `stray`.

**Stalk (second half), U1 and U3.**
- Interceptor on `Route_PlanLocked 0x82C6E0`. Only on the sim thread (`[0x11D8A8C]`) and only inside a sampling window (5 s every 20 s, at most 3 plans per window, 24 per run) is the call followed with Stalker; `onLeave` unfollows.
- The JS transform puts a CModule C callout before every memory-writing instruction: capstone access `w`/`rw`, plus x87 stores and `cmpxchg`/`xadd`/`xchg`, which capstone marks as reads [verified on Frida 17.23.3]. `rep` string stores use `ecx` times the element size. The callout keeps every written address in `0x1146000-0x1235009` (`.data` + `.tls`) with its count, first writer and number of plans. `fs`/`gs` writes are only counted.
- Coverage: block starts in `0x66AB70-0x66AC53` compiled during a plan, plus a callout counter on `0x66AC37` (the load of `0x1158580`), per plan.
- `Lock_Acquire 0x4E16F0`, `Lock_Release 0x4E17B0`, `0x4E3F90`, `0x78F2B0` and `0x791C00` run natively (`Stalker.exclude`), so their writes are not recorded (the pool locks of §2.2 #4-#6 are listed as known for that reason).
- Cost guards: each followed plan recompiles its blocks (estimate 50 ms - 1 s stall on the sim thread). A window close forces an unfollow, a plan slower than 3 s stops stalking for the rest of the run, and 24 plans is the hard cap.

**Hook clash.** `tools/frida/stutter-profile.js` hooks `0x82C6E0` and `0x81B2A0` (inside the plan). Choice: **never run both**. `profile-world.ts --watchstalk` does not start the stutter profiler, and the strict prologue check refuses a patched prologue, naming a leading `e9` as another Frida hook. A shared hook would also let Stalker follow into the profiler's JS listeners.

**agent.js.** Its exception handler is installed only with `ts3probe.py --exception-stacks` (the queue does not pass it). When it is installed it may see a watch hit first: it records the first 3 per site (at most 10 per second) and returns false, so the hit still reaches this handler.

Output: `<tag>-watchstalk.json`. Progress line every 30 s. Fail-fast: two 30 s checks without a route replan (watch phase) or without a sim-thread `Route_PlanLocked` call (stalk phase) end the run with the reason.

## 3. How to run and read

- Dummy test first (probe-safety rule): `python tools/probe/watch-stalk-test.py` (32-bit `ping.exe`, ~2.5 min, prints `RESULT PASS`). PASS 2026-10-18.
- Report self-check: `node tools/harness/watch-stalk-report.ts --self-check`.
- Game: `node tools/harness/queue.ts tools/harness/queues/watch-stalk.json` (jobs `bp-watch-stalk`, `ip-watch-stalk`, Spring saves, seed 12345, RouteWorker and RouteAsync off so every plan runs on the sim thread). ~9 min per job (6 min window plus load and teardown), ~18 min for the queue.
- Read: `node tools/harness/watch-stalk-report.ts probe-out/profile/<tag>-watchstalk.json`. Pass for the run: reason `complete`, nothing refused, routes > 0, plans > 0, no `WARN` line.

## 4. Expected verdicts and rules

| Item | Expected (docs/101) | Report says | If not |
|---|---|---|---|
| U10 | hits only at `0x7654C1` and `0x765590` (the IC writers), plus zeroing on route reuse (`Route_ctor 0x75D4B0`, `0x760200`, `0x760370`) and accesses after the vtable changed (`freed`) | `U10: verified` | `U10: REFUTED` lists each unknown site. Look at the instruction before each address: a real read of a live route reopens docs/101 §5 |
| U10 caveat | at least one writer hit | `U10: no verdict` when routes were watched but no writer hit (the watch was never shown to fire) | rerun with longer holds |
| U1 | every written address is in docs/101 §2.2 (26 items) or a pool lock | `U1: verified on N sim-thread plans` | `U1: REFUTED` lists the new addresses with their writer: add each to §2.2 with a redirect plan |
| U3 | `0x66AB70` runs only through H13 (deferred footprint room-id refresh at quadtree unpin), so in some plans or none | `U3: verified ... in k of N plans` or `U3: not seen in N plans` | either answer closes U3; "not seen" with N ≥ 20 makes #2 low-priority for G |

## 5. Limits

- U1 is on sim-thread plans (RouteWorker off), not on the worker that docs/101 §8 names. The closure under `Route_PlanLocked` is the same code, but per-thread paths (TLS, job-system handle #7) can differ. A worker run needs the stalk phase pointed at the worker thread id instead: one parameter, untested.
- Sampled plans only (≤ 24 per world). Rare paths such as water plans, lazy builds or deferred quadtree work show up only if a sampled plan takes them. The report prints how many plans were followed.
- Excluded functions are not checked. Writes into `.data` by heap code called from the plan are recorded, because the address decides, not the module.
- Watch hits give the instruction after the access. A hit inside a function the report does not know is listed raw. The zeroing bound (0x600 bytes after each zeroing writer's start) is an inferred size.
- 4 routes at a time, 30 s each: a reader that runs only at save time or on route destruction is caught only if it happens during a watch.

## 6. Results

Not run yet.

| Job | Run | U10 | U1 | U3 | Plans followed / max ms | Routes / hits / stray |
|---|---|---|---|---|---|---|
| bp-watch-stalk | | | | | | |
| ip-watch-stalk | | | | | | |
