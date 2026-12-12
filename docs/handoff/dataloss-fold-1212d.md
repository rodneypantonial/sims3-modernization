# 1212d: the three data-loss fixes folded (2026-12-13, stopped at the context cap)

Branch `merge/integration-1212d`. Merged: 766ea25d9 (page-in gate), 078ed9a45 (short page-in found and retried), 3fbee966c (travel hold, `kCloudedTravelHold` off). ts3fixes compiles; selftests recloud, saveguard, cloudedsliced, travelhold pass. savebarrier passed on 3fbee966c. NOT run in the game.
Decision (Rodney, 2026-12-13): no forced repro. `bugfix/short-pagein-repro-1213` is cancelled, do not merge it. Proof = offline tests, a static gap review, then the normal queues with the two forbidden log lines.

## Where the three meet [read in code]
1. Waiting is not short: `CbPageIn` returns at the gate, before the native load, `SgLoaded` and `SgPageInEnd`. The wait inside `CbClearEnsure` returns rc -7, which `SgLoaded` passes on and `CloudedSaveGuardCore.Partial` refuses.
2. A short lot holds a trip: its row stays (`ClRowEnds`, rc -23), so `SgOut()` lists it; `SgPageInEnd` adds an `sSgShort` entry. `ThWork` and `ThLeft` read both. `SgWait` lets a save load it at once, also after it was given up on. Only when the switch is on.
3. Row ends: gap found and fixed. When the page check threw, `SgLoaded` let the row end. Now the page's ids decide, a lost one is short.
   Limit, not changed: a born or save-load deferred row has no re-cloud census, so `SgLoaded` does not judge it. `CbFinish` judges it after script init; its row is gone by then, the first save is refused and a later one writes it (the existing rule). `saveguard-off` (harness) also lets a short row end.
4. The save ends: `kMaxPasses` 4, `SaveRetry` 10 s / 30 s over all passes, one last try per lot; the hold ends after 3 attempts without a new low. A stuck drop only makes page-ins answer false.

Second gap, fixed: a stuck drop stayed at the head of the sliced queue and held back every other lot and the background fill. After the 5 s report it leaves the queue (`RcDropStuck`); the scan asks again when the handle is gone. Before the report it can still hold the queue for up to 5 s.

## queue.ts changed: its mutant record is NOT valid any more
`NEVER_LOG` has two new lines (short page-in, stuck handle) with cases. Neither was run: a game queue was running. First thing when no game queue runs: `node tools/harness/queue.ts --self-check`, then its mutants.

## Left
1. Fixes from the independent reviewer (it reads 3fbee966c; the two fixes above are newer).
2. Registry: rows 9336-9339 are in docs/registry.md. `registry-reservations.json` of this branch has no 9336-9339; the main checkout has at least 9339, uncommitted. Use the repo's tool, do not touch the main checkout.
3. docs/51 entries (items in the two page-in handoffs), index, PLAN, fix ledger. travel-save-hold brought its own docs/51 and index lines.
4. Mutants again: CloudedSaveGuard.cs (two new markers, not run), CloudedSliced.cs, CloudedRecloud.cs, queue.ts.
5. Version above 0.36.353, native Steam and EA, ts3fixes (standard, -on, -homeskeep, -homes, -noauto), ts3agent; register, read back.
6. Full selftest at low priority, then the gate.

No run of this agent is alive.

## FIRST: findings of the independent review of 3fbee966c (NOT fixed)
Checked by reading the code, all hold. Line numbers are of 3fbee966c. Rule: every exception, timeout or early return ends as "not loaded, page kept, marked short, logged", never as loaded. Each fix needs a selftest or mutant that fails without it.
1. `CloudedBorn.cs` 1648-1672 (`CbPageIn`): native gave 0 / -21, then a throw in `CbKeptNote` / `CbKeepLiveRead` / `CbLedger` skips `SgLoaded`; the outer finally calls `Done` with that rc and the row ends as loaded. Proposed: `bool judged` set right after `SgLoaded`; in the outer finally, not judged and rc 0 or -21 becomes -99 before `Done`, and the short mark is set there too (the throw also skips `SgPageInEnd`). The same throws inside `CbClearEnsure` after its page-in lose the rc: there rc is still -7, so `Done` keeps the row, but no short mark is set.
2. `CloudedSaveGuard.cs` `SgLoaded`: after the verdict a throw in the counter, `ShortLine` or the log skips `return kRcShort`. Decide the return value first, put counter and line in their own try. The catch of the page check is fixed already in b05c60097; `SgValid` inside that catch can still throw: count that as short.
3. `CloudedRecloud.cs` 1781 (flush catch) and any throw in `RcSliceEnd` before `sRcLots[id] = rl2` (1855) leave no `RcLot`: no handle gate (1653), no count check. Make the entry before anything that can fail, or write it in the catch. Look at the other callers of `RcSliceEnd` too.
4. Travel hold (off): `CloudedTravelHold.cs` 63 takes every result but 11 as ok (`SbRunOnce` also answers kOtherError when a Sim-less NPC refuses the save); 100 lets the trip go when the caller cannot yield; 112 and 151 have no try around `ThHold`, so a throw drops the trip home or the town switch. Fix if small, else an open item that blocks turning it on.
More may follow in `docs/handoff/review-dataloss-1213.md` on `review/dataloss-1213`. The long selftest waits for its final report; version, registry and docs do not.
