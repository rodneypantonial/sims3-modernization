# lot-race-1214 handoff

Nothing here was compiled or run (game tests ran beside it).

Done
- G1 is real in the code: `ClPageInImpl` had no check of its own. Native refuses a nested load (-2), managed keeps the flight and
  queues the asked lot in `sCbAfterFlush` (line `pagein-nested`). `sCbNow` = the lot between its native load and Done.
- G3, G5 native. G6 `CbFirst`. G4 `PwFacts`. A full `sNevFlush` list is logged.
- Save: "as is" meant EA writes whatever stands on the lot. `SgOut` now also names the lot in flight, the lot in its page-in and the
  half dropped lot, so a normal save is refused. Travel and town move cannot be refused (EA ignores the result).

Open, with places
- G2: `PwLotWhole` (PlayWait.cs) and the start of `WaitForLotHook` (runs in a task): while the lot is still clouded, wait 50 ms with
  Sleep(0) and call `CbFirst` again, limit 10 s, stop when `CbBackedOff` or `SgHold`; then playwait-1214's `PwFlow.Retry` takes over.
- `CbAfterFlushStep` (CloudedBorn.cs): `Next` takes the entry out, so a page-in that then fails leaves the list. Put it back unless
  `SgHold` / `SgWait`.
- Needed load waiting over 5 s: goes first (`SpiStep` pick), backoff cleared once, error line. Count from max(asked, deadline).
  A flight over 5 s: `SpiSliceRest("limit")` in `SpiStep`, not while paused. Preloads never block a late needed load.
- Drop over 5 s of unpaused time: `RcSliceFlush` in `RcSliceStep` (`RcSlice.T0` includes pauses).
- Take-out retry over 60 s (`RcStep`, " in flight"): the drop exists, line and counter are missing. A reader of a lot whose take-out
  only waits for its retry should cancel the job (`CbFirst`, `sRcJob` / `sRcRetryAt`).
- 8 ms step limit: `CloudedSlicedCore.kMaxMs` 10, `kEdgeMs` 35, `kCeilingMs` 50 and `RecloudCore.kSliceBudgetUs` 10 ms are above it;
  35 and 50 are an earlier decision for a waiting household Sim.
- Save limit: `CloudedCore.kSaveRetryMs` is 10 s, travel is 30 s (no refusal after it), left as it is. The limit counts retries only,
  not the loading work. Line and counter for the limit are missing.
- One place for all limits, counters (slots 9377-9382 reserved, array size not raised), forced test steps for G1 and G2, managed
  mutants, the per-lot record.

Measured in 199 recent logs: drops p50 64 ms, p90 266 ms, max 2.7 s; page-ins up to the end of their check p50 2.1 s, p90 7.6 s,
max 14.2 s. So 5 s is safe for drops, but would be hit often by loads if the check is counted.

Must run: native build and selftest, ts3fixes build, selftests cloudinggates, cloudedsliced, frozenpageout, saveguard, savebarrier,
playwait, recloud, then selftest-all, and the five new mutants in clouded.cpp; the save matrix (save path changed).
