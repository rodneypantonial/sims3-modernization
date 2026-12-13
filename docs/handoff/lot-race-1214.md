# lot-race-1214 handoff

Nothing here was compiled or run (game tests ran beside it). Open: the route check (5) with the household gap, then 6.

Done
- Earlier: G1, G3, G4, G5, G6, and a save with a half loaded lot is refused.
- 1 (G2): `PwAsk` / `PwLotIn` (PlayWait.cs). `WaitForLotHook` ends a running drop, pages the lot in and checks it, limit 15 s. It waits
  there and not in the Play click, because that is not sure to run in a task. `PwInFailed` is the one marked place for the retry and
  message of bugfix/playwait-1214 (`PwFlow.Retry`, `PwFlow.Tell`). A lot wait outside a loading screen is EA's own, as before.
- 2: `RecloudCore.AfterFlush.Next` moves an entry to the end; only `Done` (lot in) takes it out. Line `pagein-queued FAILED`.
- 3: slice budgets, table below.
- 4: `CloudedLimits` (RecloudCore.cs), line `lot-limit:`, counter 9379. Travel and save limits unchanged (CloudedCore).

| Slice | When | Old | New |
|---|---|---|---|
| page-in with a deadline (`kMaxMs`) | play | 2-10 ms | 2-8 ms |
| preload, fill | play, light frames | up to 10 ms | 2 ms, up to 8 if the work needs over 7.5 s |
| waiting household Sim (`kEdgeMs`, `kCeilingMs`) | play | 35 / 50 ms | 8 ms |
| take-out and id scan (`kSliceBudgetUs`) | play | 10 ms | 5 ms plus one object |
| frozen take-out steps (`kFBudgetUs`) | play | 10 ms | 5 ms plus one step |
| take-outs of the trigger (`kSliceUs`) | play | 1 ms | 1 ms, 5 ms after half of the limit |
| page-in in a player pause (`kPausedMs`) | pause | 25 ms | 25 ms, not decided |
| loading screen, save | - | whole | whole |

Not splittable below 8 ms, from 31 logs: the longest single step of a sliced page-in (p50 5.3, p90 48.9, max 154.3 ms; which native step is not
known) and one step of a take-out outside its slices, probably the end check (max 136 ms).

Longer totals [inferred, 60 fps]: at 8 ms a frame 1 s of native work takes about 3 s (35 ms: 1.5 s). A household Sim's 5 s therefore covers
about 1.7 s of work, before about 3.5 s; after it the Sim waits on, at most 30 s as before. A 726-object take-out (1.95 s of work) needs
about 6 to 8 s at 5 ms, so it can reach the 5 s limit; the rest then runs in one step. That step is a visible hitch.

Open
- 5, CloudedRecloudTrigger.cs `RtNpcHold`, `RtRouteTo`, `RtCrosses`, `RtPathHolds`; nothing is changed there yet. Order per Sim and lot:
  (0) group: whoever carries, holds, drives or is ridden by a household, selected or unknown-scope Sim counts as household, over all levels;
  an unreadable group counts as household. The gap: `s.Parent != null && v == null` leaves as "carried" and the carrier is then judged as a
  plain NPC. Proposal: docs/handoff/fold-next-1214.md on merge/fold-next-1214 (6db449e35); do not merge that branch.
  (a) plain NPC groups: squared distance to the lot's box over the limit = does not hold, its route is not read. `RtRouteTo` runs before
  `RtCrosses` and must obey it too: its `RcReach` walk (5000 nodes) is the likely cause of the 44-65 ms steps.
  (b) box of the route points against the lot's box. (c) segments, only within the limit. Household groups: (b) and (c) over the whole
  route; an unreadable route holds every lot. Positions and boxes once per scan and Sim. Same order again before the take-out.
  The limit must cover the fastest car at the highest game speed for 5 s plus the last check; 250 m (`kCldFarM`) is not checked yet.
  Name the page-in on arrival (start at `CaStep`, CloudedArrive.cs). Counters 9380-9382 are reserved for distance / box / segments.
- 6: forced steps for G1 and G2, the per-lot record.
- A reader of a lot whose take-out only waits for its retry does not cancel that job yet.
- `CloudedCensusTest.cs` line 1463 models the old 10 ms preload budget.

Must run: native build and selftest, ts3fixes build, selftests playwait, recloud, recloudtrigger, cloudedsliced, cloudedcensus, frozenpageout,
cloudinggates, householdexempt, saveguard, savebarrier, then selftest-all with the mutants; the save matrix (save path changed).
