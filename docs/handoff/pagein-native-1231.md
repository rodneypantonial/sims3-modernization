# Handoff: long native page-in steps (pagein-native-1231)

Branch `feature/pagein-native-1231` from `merge/clouding-join-1231` f1e9048594. Goal: at most 200 ms per step in play, target 50 ms.
State 2026-12-31: **the freeze is NOT fixed.** Only item 1 (the measurement) is built. Not run in the game, no switch, no queue run. A measurement queue and its build are ready (last section).

## Built
The `sliced-pagein: done` line ends with `max-req=<kind> max-req-us= max-req-slice= max-req-obj= max-req-vt=`: the longest single piece
between two budget tests. Always on. Kinds: `begin`, `drain`, `create`, `progress`, `destroy`, `lot30` = one served request;
`fiber` = EA's own code between requests before the drain, `tail` = the same after it. A create also gives the record's object id
and the native vtable of the object. That is not the script type: look the id up in the managed logs.
Code: `ClSlPiece` / `ClSlKindName` in `clouded-sliced.inl`. The host test makes a create, the drain, a destroy and the tail slow in turn.

## What is long
From `sliced-pagein: done` lines in 354 logs since 12-26 (885 page-ins, all sliced):
- [verified] The time is inside `ClSlRun`. `max-slice-us`: median 48 ms, p95 378, max 834; 260 of 885 over 200 ms. In the lines that also
  have `max-frame-us` the start, lock waits and finish add at most 83 ms to it. So lock waits, page open and post are not the main cause.
- [verified] One slice is long, the others are short: the median of the other slices' average is 6-9 ms.
- [verified] A garbage collection is not needed for it: 383 page-ins had none in a slice (`gc-main` + `gc-fiber`; a collection by the worker thread is not in these counts), and 127 of them were over 200 ms.
- [inferred] It is the drain. It is served whole. In the one log looked at for this (lot 6C11001C941BF980, 487 ms, 93 objects)
  the last script lines before `done` are `ScriptProxy.PostLoad` > `OnLoad`, which run in the drain. The first run with `max-req=` settles it.
- [inferred] The begin is mostly solved: `CloudedReadSlice` already reads the script records in slices, but only for a preload lot (no
  Sim reason). For other lots the begin stays whole and can be the long piece.
- Not split: how the drain divides into binds and post-loads. No create type is proven long on its own.

## Next, in this order
1. **Binds.** The drain `0x94EF80` (1.67) binds each queued row through `0xD7EC50`, then calls `EndLoadObjects` at `0x94F109`
   (docs/51 V-660-71). Plan: when `CL_SL_END` comes from the fiber, run EA's drain on the fiber, with proxies at those two call sites that
   post new kinds `CL_SL_BIND` (cut after, like a create) and `CL_SL_POSTLOAD`. Mono must still run on the main stack. Read `0x94EF80`
   in both exes first: every call in it that can reach the script VM needs a proxy, and the 1.69 addresses are not known yet.
2. **Post-loads.** docs/384 section 1 row 4 says the post-loads of one stream cannot be sliced (all binds, then all post-loads, then all
   inits, marked verified). The task asks for budget tests inside the drain, so this conflict must be settled first: read
   `ExecutePostLoads` and say whether keeping the order over several frames is enough. If post-loads are the larger part, slicing only the binds
   will not reach 200 ms.
3. Between slices, half-bound objects become possible (today every bind is in one step). Check what finds them: typed world queries,
   save, re-cloud, quit cancel (`ClSlReap`, `drained`), and the `sTaskStates` / `mObjectGroupReader` statics.
4. **Tail**: allow a cut after `CL_SL_DESTROY` and `CL_SL_LOT30`. Today the lot's vtable copy exists only inside a slice; a cut there must take it off
   and put it back around each slice (`ClSlVtRemove` / `ClSlVtInstall`). `ClSlLot30` stays valid after removal.
5. Switch (old behaviour at 0), tests and mutants for a slow drain and tail, a resumed tail and a save in between; docs/384, PLAN.md, registry.
6. Repro and queue for EA 1.69, both arms, lots 08F3005501B73BF0 and B128002ADF784A80, verdict on the longest step in play; dry run, test-audit.

A cheap first step is one existing page-in queue with this build, only to read `max-req=`: it shows whether 1, 2 or 4 matters.

## Traps
- `max-slice-us` also counts a flush (budget 0), which is never cut on purpose. Compare only page-ins without a flush.
- Budget 0 paths (save, mode change, sync readers) stay whole. `CbFinish` belongs to feature/clouding-pagein-1231, the step log line to
  feature/clouding-steplimit-1231.
- The worktree has no `game-copy` link yet.

## Checks
- Steam 1.67 and EA 1.69 (`/DTS3A_TABLE`) compile. `costlines` selftest passes.
- Native selftest: ok on the second run. The first stopped at a timing assert in another test (`tailunlock-test.h:261`) on a busy PC.
- Not done: mutants, `selftest-all`, gate-check, build registration.

## Measurement queue pagein-maxreq-1231-ea (2026-12-31): startable, NOT RUN
- `queue.ts --self-check` ok. `queue.ts <queue> --dry-run` rc=0, `test-audit.ts --at start <queue>` rc=0 (open P lines: pending ledger rows of other branches, 4 flake candidates).
- EA 1.69 set `pagein-maxreq-1231-ea169` (asi, rc ini from `ea-ini.ts`, ts3fixes, ts3agent) built from f82b9c5deb, in `game-copy`, registered under its own lineage `pagein-maxreq-ea169` so no other queue is repinned to it. Commit 492feca484.
- No save_game step; `save: menu`.
- Steps changed: a new game has no born list, so no lot is born-clouded ([verified] `ClWhy` defers only lots in the skip list, which the job clears). The camera-only smoke could not page anything in. Smoke is now `recloud_all`, `recloud-in`, pending count; tour lost its first camera tour. Both need `recloud_all: out` 10 or more. Timeouts 50 and 65 min.
- `recloud_all` and lots a Sim needs ([verified] `CloudedCore.RecloudDecide`): household, active, near a household or selected Sim, Sim on it or referring to it, objects in use and unknown facts are refused, so those lots stay loaded. NPC-home rules are lifted only when de-sim clears the Sims.
- Still unproven: that the new game gives 10 or more eligible lots ([inferred]: the farwalk run of 12-28 re-clouded and paged in about 20); that `recloud-in` finishes in its 180 s wait; run time of either job.
- docs/384 question (can post-loads be sliced): NOT looked at (context cap).

Start (not done), from `C:\ts3wt\pagein-native-1231`, only when no chain or job runs:
`node tools/harness/queue.ts tools/harness/queues/pagein-maxreq-1231-ea.json`

Source runs (EA 1.69): `farwalk-status-1228-rerun1` sv-farwalk-street-ea, 19 page-ins, 12 over 200 ms, max 428; job took 22 min. The same ts3native.log is copied under `recloud-biglot-*-1228` and `save-matrix-recloud-big-lot-1228` names (stale copies of failed jobs): do not count them as runs.
