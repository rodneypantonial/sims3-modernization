# 157. P5 / P5b / P5c failure modes and fault injection

Date 2026-10-22. Static read of `native/ts3native/p5.cpp`, `p5b.cpp`, `p5c.cpp`, `p4.cpp`, `p4clone.cpp`, `replay.cpp` and the routing call path in `ts3native.cpp`, plus new selftests; no game run. Ledger §244. Background: docs/94 §19-§22 (P5 refusals, lazy stop, faults, tripwires, nr skew, mod guard M2-1..M2-3, VerifyEvery, P5b/P5c windows), docs/88 design G, docs/67 §10 (crash H) and §11 (crash I).

Question: in how many ways can Mode=2 (P5), the lent lock (P5b, `ReleaseLock=1`) and FreeLock (P5c) fail in a live game, where is each failure caught, what does the code do then, and does a test prove it.

Result: 21 failure modes. Before this work 8 had no test of their recovery path. Now all 8 are covered: by fault-injection hooks in a test-only build (`TS3N_FAULTINJ`, §2) and by new selftests. No real bug found. Three open risks remain, all by design: §3.

Line numbers are the ones on this branch.

## 1. Failure modes

Legend for the "recovery" column: **game** = the request is answered by the game's own plan (`PlanLockedBody`, p5.cpp:266); **off** = the feature turns off for the session. Tests: `TestP5` (selftest.cpp), `TestP5b` (p5b-test.h), `TestP5cIn` (p5c-test.h), `TestP5Fault` (p5fault-test.h, new), `TestDestroyPark`, `TestP5PreLock`, `TestTailUnlock`, `TestApex`, `TestH2Threaded`.

| # | Failure mode | Detection point | Recovery | Test before | Test after |
|---|---|---|---|---|---|
| 1 | Access violation (or other exception) in the clone run, lock held (no lend) | `P4Guarded` `__except` p4.cpp:752, log `P4 FAULT in a clone run` p4.cpp:892; `P5Off(P5_OFF_FAULT)` p5.cpp:251 | game; copy discarded (`P4REL_DISCARD`); P4 and Mode=2 off; log | `TestP5` variant 5; P4 part A | same |
| 2 | The same fault inside an open P5b / P5c window | as 1; `P5cTake` p5.cpp:230 retakes `+0x918` before the answer or the game's plan | game (under the retaken lock); window closed; P4 + Mode=2 off; the next job runs as plain A10 | **none** | `TestP5Fault` F1 (P5b), F2 (P5c) |
| 3 | Fault while the EA heap lock is held (crash H shape, docs/67 §10) | `P4EaHeapUnlock` p4.cpp:805, called p4.cpp:873; log `EA heap lock released (n holds ...)` | the orphaned heap lock is released, then as 1 | `TestP5` (no lend), P4 part A | + `TestP5Fault` F2 inside a P5c window |
| 4 | Stale clone at entry: world closing or a save running (`rtClosing` / `rtBusy`) | p5.cpp:202 | game (reason epoch) | `TestP5` rtBusy | same |
| 5 | Stale clone during the run: P3 epoch moved, world closed mid-run | p5.cpp:244 (`rtClosing`, `rtBusy`, `g_spEpoch`) | game (epoch); Mode=2 stays on | `TestP5` variant 12 (epoch only) | + `TestP5Fault` F4 (`rtClosing` set inside a lent window) |
| 6 | Stale clone: a recorded routing write after the START cut (P5c) | `P5cStaleEarly` p5.cpp:205 (before the acquire), `P5cStale` p5.cpp:248 (after the run) | game; skips acquire and run when known early | `TestP5cIn` (stale before / inside the window) | same |
| 7 | Provider refusals: cut replaced, world moved, no clone, lot not rebased, portal pending, consumer timeout / lock | p4clone.cpp:832, 844, 852, 862-873 (`snPcRefused[]`, `g_pcAcqWhy`) | game (mat / epoch); hold ended (`PcHoldEnd`) | P4 part B, `TestPcMode2`, `TestPcLazyKeep` | same |
| 8 | Memory pressure: the clone build cannot allocate | `RpAlloc` NULL replay.cpp:96 -> `ok = false` p4clone.cpp:882, refusal `PS_COPY` p4clone.cpp:940; replay consumer faults counted `rpFaults` | game (mat); the provider hold released | **none** | `TestP5` FI_OOM x 64 (each released to the provider, answered by the game) |
| 9 | Refusal storm (any refusal on every job) | `m2Fb[]`, `m2FbNr`, `snPcRefused[]`; P5 5-minute log line (`P5Log5`, p5.cpp) | game per request; no breaker: Mode=2 stays on | **none** (single refusals only) | `TestP5` 64 refusals in a row: all answered, Mode=2 on, no hold left |
| 10 | Window refused at open: switch off, verify without VerifyLend, not the owner, a waiter inside `Lock_Acquire`, no job / other lock | `P5bOpen` p5b.cpp:116-133 (`p5bRefused[0..3]`) | the run keeps the job's hold (A10 behaviour) | `TestP5b` refusals | same |
| 11 | Lend not returned in time: an admitted steering / gate / P5c holder keeps the lent lock | `P5bRetake` loop p5b.cpp:148, watchdog p5b.cpp:160 (`p5bWatchdog`, log every 2 s with the owner thread) | waits it out (admitted holders wait for no job, docs/83 §1); answer still taken | asserted 0 only | `TestP5Fault` F5 (holder keeps it 2.3 s: watchdog 1, answer taken, no hang) |
| 12 | Tripwire in a lent window: managed call, world event, live `+0x918` acquire (livelock), lazy build | `P4Abort` p4.cpp:268 -> `P5bAbort` p5b.cpp:198 retakes before the call goes on; 3 managed / event -> `P5Off(P5_OFF_TRIPS)` p5.cpp:250 | game; window closed at once; Mode=2 off after 3 (P4 stays on) | `TestP5` variant 13 (no lend), `TestP5b` livelock every 8th lent job, `TestP5` variant 9 lazy | + `TestP5Fault` F3 (3 managed tripwires in P5c windows: each retaken, third = off) |
| 13 | Door ask from a lent run | `P5bAsk` p4.cpp:438 / 450: retake before the ask, reopen after | the ask runs under the job's hold, disarmed | `TestP5b` (door asks under the hold) | same |
| 14 | The sim waits for the job while it owns the lent lock (save, load, travel, D2 writer, `WaitJobDone`) | `P5cHandBegin` p5c.cpp:210 (from `WaitAsyncDone`, `WaitJobDone`, `P5cNrEnter` routegate.cpp:261 / rtsites.cpp:170) | the lock handed back, the whole job waited, the levels taken again; FreeLock off for the session (p5c.cpp:217), log | `TestP5cIn` (save with the lent lock, job >= 380) | same |
| 15 | Save / load / travel / world close in a P5b window (the sim never owns the lent lock outside steering and gate leaves) | `g_async.state` stays `A_RUNNING`: `RtWaitJob` rtsites.cpp:76, `WaitAsyncDone`; new world = new `g_rgLock` (`PlanLockedBody`), `P5bOpen` refuses another lock (why 3); M2-3 re-read per world p5.cpp:123 | waits for the job as A10 | `TestP5b` (saves / destroys wait), `TestRouteEnforce` (closing drains) | + F4 |
| 16 | Sync plan on the sim inside a P5c window | ts3native.cpp:2253 `P5cPlanHere` | the plan runs on the sim under its own hold, no job wait | `TestP5cIn` (sync plans) | same |
| 17 | Destroy of an object the IC frame or the clone run references | P5b: destroy waits (`RtWaitJob`); P5c / DestroyPark: `P5cPark` p5c.cpp:96 (kept waits `p5cKeptWait[]`), flush p5c.cpp:157 refused while a job runs (`p5cFlushRefused`), count low leaks instead of a double free (`p5cCountLow`), crash I ring `P5cRelMatch` p5c.cpp:136; a destroy counted in the window = nr skew | game when nr != 0 (`m2FbNr`); objects freed only at a no-job flush | `TestDestroyPark`, `TestP5cIn` (use after free faults the test), `TestP5` variant 6 | same |
| 18 | Mod guard: a foreign hook on a clone-run site (M2-1), MonoPatcher (M2-3), managed swaps (ts3fixes, MonoPatcher) reached from the clone, Apex loading late and patching a site | M2-1 `P5SiteChanged` p5.cpp:116 at each armed START; M2-3 `P5ModGuard` p5.cpp:123 (log only); managed swaps = tripwire 12; Apex's late thread apex.cpp:144 only gives back `0xAB12AF` (not a P5 site) | Mode=2 off (M2-1); log only (M2-3); as 12 | `TestP5` M2-1, M2-3; `TestApex` | same |
| 19 | `FbJobCapMs` firing inside a lent window | cannot: the clone run starts at `PlanLockedHook` -> `P4LivePlan` ts3native.cpp:2350, before `CallPlan` / `CallPlanBudget` ts3native.cpp:1709, so the worker's `t_budget` is off in it [verified, code]; a foreign kind-3 job's deadline (ts3native.cpp:2167) counts the clone's time and cuts only the fallback game plan | none needed; a foreign clone run is uncapped | **none** | `TestP5` FI_BUDGET (deadline already past: the clone answer is taken whole) |
| 20 | H2 hold, TailUnlock, pre-lock | H2 gates job starts only (docs/149), a running job's window spans the Locomotion pass and steering is the admitted class; TailUnlock refuses while P5b is open; `P5PreLock` p5.cpp:141 waits at most `kPcWaitMs` (p4clone.cpp:33) holding nothing | no new state | `TestH2Threaded`, `TestTailUnlock`, `TestP5PreLock` | same |
| 21 | Deadlock: retake waits for a sim holder that waits for something the worker holds | the worker holds `g_rpUse` through the clone run; the sim never takes it: `RpDrain` runs on the replay consumer (replay.cpp:3316) or on the worker when unthreaded (p4clone.cpp:819) [verified, grep]; the consumer never waits for `+0x918` while holding `g_rpUse` (replay.cpp:3154) | none needed | static only | static only |

Uncovered before: 2, 3 (inside a window), 5 (world close mid-run), 8, 9, 11 (positive watchdog), 12 (managed tripwires inside a window up to the off switch), 19 = 8. Uncovered after: none of these; row 21 stays static (a deadlock test needs the missing wait to exist).

## 2. Fault injection (`TS3N_FAULTINJ`)

Test builds only. `selftest.cpp` defines it before including `ts3native.cpp`; a live probe build sets `CL=/DTS3N_FAULTINJ`. A release `ts3native.asi` contains none of it (build.cmd's release line has no define).

- `p4.cpp`: `FI_*` bits and state near `P4CloneAcquire`; `FI_OOM` turns a granted acquire into a copy failure (released to the provider, `P4_AB_MAT`); `FiInRun` (after `P4EaHeapUnlock`) runs inside `P4Guarded`'s `__try` on the worker in a Mode=2 clone run, with the P5b / P5c window open if the job lends: `FI_MANAGED` (`P4Abort(P4_AB_MANAGED)`), `FI_AV` (write through NULL; with `FI_EAHEAP` first enters EA's heap lock `[0x11CB864]+0x4E4` and bumps its depth word, crash H's shape), and selftest-only `FI_STALE` (a recorded write after the cut), `FI_CLOSE` (`rtClosing` set), `FI_BUDGET` (records `t_budget.on` in the run).
- `p5.cpp`: `P5Plan` picks the bits per plan: every `FaultInjectEvery`-th armed Mode=2 plan injects the next bit of `FaultInject` in turn (`FI_EAHEAP` only modifies `FI_AV`), log `FaultInject: Mode=2 plan ... injects 0x..`; a bit the plan never reached is dropped at its end. `ApplyP5` reads `[RouteSnap] FaultInject` masked to the live-safe bits 1, 2, 4, 8 (OOM, managed, AV, EA heap) and `FaultInjectEvery` (default 10). `FI_STALE` and `FI_CLOSE` change shared state (`g_spWrites` without a record, the real closing flag), so live builds never read them.

Selftests (all in the normal selftest run):

- `TestP5` (single thread, P5b off): 64 `FI_OOM` jobs in a row, each released to the provider with no flags and answered by the game, Mode=2 still on; `FI_BUDGET` with a past FbJobCapMs deadline on the thread: `t_budget.on` 0 in the clone run, answer taken.
- `TestP5Fault` (p5fault-test.h, threaded, in `TestP5b`'s fake world: real `CRITICAL_SECTION` `+0x918`, `P5bWorker`, the sim taking the lent lock as steering in every open window): F1 AV in a P5b window, F2 AV with the EA heap lock in a P5c window, F3 three managed tripwires in P5c windows, F4 world close mid-run, F5 a 2.3 s steering holder. Every job: no hang (8 s limit), an answer in the route's list, window closed, `g_p5bIn` 0, `g_p5cJob` 0, the worker owning `+0x918` at the IC's tail, frame object intact (`P5bWorker` checks).

Day verify queue `tools/harness/queues/p5-fault-verify.json` (not run): `bp-p5-fault-trip` (`FaultInject=3` every 10: managed / OOM alternating, third tripwire turns Mode=2 off) and `bp-p5-fault-av` (`FaultInject=12` every 20: one AV holding the EA heap lock in a lent P5c window, P4 off, the game runs on). 5 min each, noisy machine OK, pass rules in the job notes. Needs `game-copy/ts3native.asi.faultinj` (build steps in the queue note).

## 3. Open risks (by design, not fixed here)

1. **Retake watchdog has no escalation** (row 11). An admitted holder that blocks on the job through a wait site that is not routed through `P5cHandBegin` would hang the worker with a `P5b: worker waited` line every 2 s. Known wait sites are covered (row 14); a new one added later would not be. Mitigation today: the queues stop on that log line. A timeout (hand the job to the game's plan and turn P5b off) needs a way to abandon the clone run's frame while the holder still runs: design only.
2. **Refusal storm cost** (row 9). Each refused job can spend up to `kPcWaitMs` (50 ms) in the acquire; with the lock not lent early (`PcAcquireOwnOnly` false) that is under the job's `+0x918`, so the sim waits too. Correctness holds (every request answered); a breaker (Mode=2 off after N refusals in a row) would trade it for coverage. Read `m2Fb` mat share in the verify runs first (p5-bundle-verify passes at mat <= 5%).
3. **`HeapCreate` failure** [inferred, not tested]: `RpAlloc` (replay.cpp:93) calls `HeapAlloc` with a NULL heap if `HeapCreate` failed. The `PcAcquire` copy path is inside `__try` (refused as `PS_COPY`), consumer paths count `rpFaults`, but a call outside a guard would fault. Only under address-space exhaustion, which takes the game down first.

## 7. P5 audit mismatch classes and the writers of the drifting fields (2026-10-24; static, existing logs, no game run)

PLAN "After the release" item 3 (a)-(c). Ledger §310 (`I-157-10` .. `I-157-13`). The P5 steps branch (`worktree-agent-a44738cbbd2c17f55`, not merged here) holds this doc's §4-§6 with the I-157-6 reading of the same mismatches ("the 0.36.2 cover erases the game's own leftover leaves"); this section is the per-line classification under it and the writer list it did not have.

### 7.1 Tool

`node tools/p5-mismatch-report.ts [--filter <regex>] [log ...]` (set `TS3_REPO` in a worktree; `--self-check`). It reads the replay audit lines of `replay.cpp` (`snap replay audit MISMATCH lot ...`, the next hold's `snap replay audit diff ...` entry and summary lines, the P5 branch's `N of the M only-live entries are on an FME no live map node holds` line) and the P3 image audit lines of `snap.cpp` (`snap audit MISMATCH <input> key ...`). Classes, per listed entry, an audit taking the class of most of its entries:

| class | rule | what it means |
|---|---|---|
| owner-gone | only live, on an FME no live map node holds (needs the 0.36.35 line) | the game's own leftover leaf (I-157-6) |
| live-only | only live, the line says a live map node holds the FME | the clone misses an entry whose owner exists: a missed insert |
| copy-only | only in the clone; image audit with a larger image than live | our replay kept or added it |
| value-differs | the same footprint id on both sides; lot hash differs at equal entry counts; an image byte differs at equal size | a field changed without a record (unhooked writer) |
| unknown | only live and the owner is not logged (lines before 0.36.35), or counts differ and no diff lists the entries | the diff runs for the first 4 mismatches per session; "diff empty" = the next hold found the clone equal again |

It also groups by lot and Q (deltas, and "repeats": the same live / clone counts again after a forced rebase) and by footprint class and field (FME `+0x10`, entry `+4` / `+8`).

### 7.2 Result on the 2026-10-23 P5 runs [measured, logs]

10 logs (`probe-out/queue/*2026-10-23*{p5,redirect}*-ts3native.log`: asi.0338 0.36.33, asi.0339 0.36.34, asi.0340/0341 0.36.35):

| run | ts3native | audits | diffed | diff empty | owner-gone | live-only | copy-only | value-differs | unknown | entries live / clone |
|---|---|---|---|---|---|---|---|---|---|---|
| bp-p5-mode2-verify-0338 | 0.36.33 | 2 | 2 | 0 | 0 | 0 | 0 | 0 | 2 | 366 / 0 |
| bp-p5b-verify-0338 | 0.36.33 | 4 | 4 | 0 | 0 | 0 | 0 | 0 | 4 | 444 / 0 |
| bp-p5c-verify-0338 | 0.36.33 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 / 0 |
| ip-p5-mode2-verify-0338 | 0.36.33 | 16 | 4 | 0 | 0 | 0 | 0 | 0 | 16 | 1209 / 0 |
| bp-p5c-recs-verify-0339 | 0.36.34 | 4 | 3 | 3 | 0 | 0 | 1 (grid image) | 0 | 3 | 0 / 0 |
| ip-p5c-recs-verify-0339 | 0.36.34 | 16 | 4 | 4 | 0 | 0 | 0 | 2 | 14 | 0 / 0 |
| bp-p5c-recs-locktrip-0339b | 0.36.34 | 2 | 2 | 2 | 0 | 0 | 0 | 0 | 2 | 0 / 0 |
| bp-p5c-recs-site-0340 | 0.36.35 | 2 | 2 | 2 | 0 | 0 | 0 | 0 | 2 | 0 / 0 |
| bp-p5c-recs-verify-redirect-0341 | 0.36.35 | 6 | 4 | 4 | 0 | 0 | 1 (grid image) | 0 | 5 | 0 / 0 |
| ip-p5c-recs-verify-redirect-0341 | 0.36.35 | 16 | 4 | 4 | 0 | 0 | 0 | 0 | 16 | 0 / 0 |
| **total** | | **68** | 29 | 19 | **0** | **0** | **2** | **2** | **64** | 2019 / 0 |

- **Owner-gone 0, live-only 0: not proven either way.** Every diff that listed entries (10, all 0.36.33) predates the owner line, and every 0.36.34/0.36.35 diff (19) was empty. So the I-157-6 reading cannot be confirmed from these logs; it needs a run whose diff lists entries with the owner line on.
- **Diff empty from 0.36.34 on (19 of 19) [measured]; why is open (I-157-11).** 0.36.33 diffs listed 30-603 only-live entries each. Every later diff found the clone equal to live at the next hold, with the same `RpAuditForce` order. 0.36.34 added `RecsUnlocked` / `InsFreeInPlace` runs. The forced rebase now probably lands before the diff [inferred]. Then the diff can never name the entries, and the ring tags of §7.4 are the way in.
- **The shape is stable, not random.** All 64 lot mismatches are on Q 1 (the level index), live > clone, map node counts equal. IP lot `0x08F3005353628460` mismatched 10 times over 3 runs with exactly live 16977 / clone 16470 (7 repeats after forced rebases). `0x08F30053536284B0` was off by 12 (21329 / 21317) 9 times. The same deficit coming back after a rebase means the same writes repeat in live, with no record each time [inferred].
- **Listed entries [measured]:** 120 lines, all only live, full masks. 105 are child footprints `0xFEBF90` (ids `0xFFFFFFFF00000000` FME `0x600` on BP, `0x0000078000000000` FME `0x200` on IP). **15 are class `0xFEBA98` object footprints** (ids `0x...1605`, FME `0x200`; BP p5b lots `0x6C1100346E873E20`, `0x6C1100342B1C14A0`). So "every listed entry a child" (P5 branch §5.2) does not hold. An object footprint's owner can still exist, and those 15 may be live-only, not leftovers.
- **value-differs 2 [measured]:** IP 0339, lots `0x08F300546D514270` and `0x08F30054A57E8950`: hash differs at equal entry counts (no Q line). It is a field difference, not a missing entry.
- **copy-only 2 (image) [measured]:** BP 0339 and BP 0341 grid image audits (`snap audit MISMATCH grid`): the image is 56 bytes larger than live (2408 / 2352, 2296 / 2240), so the image kept rows live dropped. That is the P3 grid image, not the replay clone (docs/94 §22.17 path, rebuilt at the next cut).

### 7.3 Writers of the drifting fields vs our hooks

The drifting entries are Q 1 leaf entries. The leaf writers (`0x6653A0` insert, `0x666010` erase) run only inside W1 `0x665C50` / W2 `0x666750`, which P1 hooks [verified, docs/156 §3 row 6]. What decides *which* cells a remove erases is the footprint's `+0x2C` rect at remove time (docs/94 §22.24.5, §22.31). For a child `0xFEBF90` (`+0x2C` = `0x806C50`), that rect comes from the parent's level box, widened by the parent's `+0x30` when `+0x34` bit `0x2000000` is set and its child list `+0x24` is empty, otherwise by the child's `+0x10` (z). Writers of those fields, from `tools/ghidra/OffsetWrites.java` over `0x800000-0x815000` (the footprint module; +0x10: 54 stores, +0x30: 13, +0x34: 18, +0x24: 24) plus capstone reads and an E8/vtable xref scan of the Steam exe copy:

| field | writer | how reached | hooked / recorded | verdict |
|---|---|---|---|---|
| child `+0x10` (z) | `0x626270` (child vtable `0xFEBF90` slot `+0x48`: `movss [ecx+0x10], arg`) | direct calls `0x69F63A` (fn ~`0x69F540`, from `0x6A5BB9`, `0x6A5C5A`), `0x69FC36` (fn `0x69FC20`, from `0x6A8B59`), `0x84E674` (fn ~`0x84D7E0`, from `0x95667F` in the locomotion range), `0x8585F0`, `0x859240` (fns ~`0x8585D0` / ~`0x859220`, vtable slots); plus slot `+0x48` calls | **no** (no P1 site, no record; not in `routesnap.cpp` kSn) | **unhooked writer candidate** [slot and 5 call sites verified disassembly; function bounds inferred from padding] |
| child `+0x10` | `0x807400` at `0x807508` | child creation (parent set and listed) | yes, before the child's first insert (W1 copies it) | not a drift writer [verified] |
| parent `+0x30` (widening) | `0x620D80` (slot `+0x48` of the parent classes, 11 vtables incl. `0xFEB848`, `0xFEB970`, `0xFEBA98`) | indirect only (no E8 caller) | **no** | **unhooked writer candidate** [verified slot; callers unresolved] |
| parent `+0x30` | `0x807A03` in the parent's slot `+0xA4` `0x807990` (child attach: id lookup `0x628C50`, link into `+0x24` via `0x8073A0`, child `+0x48` with the parent's `+0x30`, then `+0x30` = 0) | post-load fix-up (I-94-164) | no | load time only [inferred from I-94-164]; also writes the child list `+0x24` and child z |
| parent `+0x34` bit `0x2000000` | `0x80EF33` (ctor `0x80EED0`) | construction | before first insert | not a drift writer [verified]; `0x80C9AD` (`and 0x83FFFFFF`), `0x80E106` / `0x80E150` change only the insert count bits 26-30 (W6d inside W1/W2) [verified] |
| child list `+0x24` | `0x8073A0` (from `0x8079CA` only) | `0x807990` above | no | load time [inferred] |

**Candidates for the drift: the child z setter `0x626270` with its 5 direct callers, and the parent `+0x30` setter `0x620D80` (I-157-12).** Both change the rect a later W2 erases, with no record, and that is the leftover mechanism I-157-6 names. With the 0.36.2 cover the clone erases everything and live keeps the leftovers. The callers `0x84E674` (z = 0 from the locomotion range) and `0x69FC36` (z from `0x69F590`, an object's `+0x154` child) are per-tick candidates [inferred]. A record there (a W2-style REM-bounds note, or force the parent's lots) would turn "unknown" into a known class. It would not change the clone's answer: the cover is right for the search, and live's leftovers are the game's. Not built: the next step is a watch (§8) on one child's `+0x10` in a correctness job, to see which of the five fires on the repeating lots.

### 7.4 Audit tags: ring position and drift window (built, ts3native 0.36.38; default unchanged)

Each AUDIT record now carries the ring position it was pushed at (`g_rpHead` at the cut, under the cut's `+0x918` hold) and the cut number. The consumer keeps each lot's last *equal* audit position (256-slot table, lossy). Every mismatch line ends with `(ring S, cut C, last equal ring R, N records)` or `(ring S, cut C, last equal ring none)`. The diff summary adds `audit at ring S, now T` (T = the consumer's tail), which shows whether a forced rebase could have run in between (the 0.36.34+ "diff empty" question). The records in (R, S] are the drift window. A correctness job with `ReplayAuditEvery=1` and `ReplayAuditLots=0` audits every lot at every cut (~3/s), and the window then shrinks to one cut. The frequency knobs already existed (`[RouteSnap] ReplayAuditEvery`, `ReplayAuditLots`), so no new knob was added. No counter was added (no version bump). Log text changes only; `snap-audit-report.ts` and `p5-mismatch-report.ts` match the old prefix. Selftest: the replay negative control asserts the mismatch has a ring position and an earlier equal audit of the same lot.

## 8. Hardware watchpoint helper (`[Watchpoint]`, built, default off, not run in game)

`native/ts3native/watchpt.cpp`. `WpArm(addr, len 1/2/4, writeOnly)` takes a free DR0-DR3 slot. A helper thread snapshots the process's threads (toolhelp), then for each one except itself: suspend, `GetThreadContext(CONTEXT_DEBUG_REGISTERS)`, set DR0-DR3 / DR7 (other DR7 bits kept), `SetThreadContext`, resume. The caller waits on the helper, so its own registers are set too. A vectored handler (first in the chain) takes `EXCEPTION_SINGLE_STEP` with a watched DR6 bit. It logs `watchpoint DRn hit k: <addr> len L written by eip E (value now V), thread T, stack (n) f0..f5` (first `LogHits` per slot, then only counted; stack = `CrStack` return-address scan), clears DR6 and continues; the slot stays armed. `WpDisarm(slot)` clears it on every thread. `[Watchpoint] Enabled=0` (default) installs nothing and `WpArm` returns -1.

- Use: call `WpArm` from the hook where the object is made (for §7.3: the replay's INS record of a child `0xFEBF90` on a repeating lot, `&child->+0x10`, 4, write-only). Correctness jobs only: each arm suspends every thread once (PLAN measurement rule (iii)).
- Limits: threads started after an arm are not watched (Windows starts them with DR7 = 0; shortcut, re-arm). Four addresses at most. Data breakpoints trap after the write, so `eip` is the next instruction. A debugger attached to the game takes the same registers.
- Selftest `TestWatchpoint` (`watchpt-test.h`): off returns -1; unaligned / length 3 refused; a test thread arms on its own local, a read is not caught, its write is, the main thread's write is (every thread armed), after disarm nothing is. Passed on this machine (32-bit selftest under WOW64): 2 hits, 0 threads not set.
- No game caller yet (open: pick the arm site once a correctness job is planned).
