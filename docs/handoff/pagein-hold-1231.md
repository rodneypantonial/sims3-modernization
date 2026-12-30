# pagein-hold-1231: the unbound hold no longer grows with the number of lots (release blocker)

Branch `bugfix/pagein-hold-1231` from b9175ca0db (contains `bugfix/pagein-starve-1231`, replaces it for the fold). Built and tested offline, NOT RUN in game, build not registered, not pushed.

## What the hold protects
- Before its replay, a page-in check waits while the lot is "unbound": an object of its own list has neither a started nor a queued script, above the mark's script-less count (`CloudedCore.CheckHoldUnbound`, `CbEnsureState`) [read in code].
- rc1219 C2 (docs/370, docs/51 §865): judged and replayed before the start-up, a born lot was short (SoilAutoPlant plant + seed, 18/26) and EA's world-start fixups ran on objects without scripts [count timing verified there; cause inferred].
- 60 is `kCheckMaxPasses`, the older check ceiling reused, not measured [no measurement found in code or docs].
- No real end condition found: "never gets a script" and "not started yet" look the same (no proxy, no pre-init proxy), so the ceiling stays.

## Change
- The hold's age is the number of `CbRunChecks` calls (one per `CbStep`, the simulate step the start-ups run on) since the check was made, not the check's own visits (`CloudedSlicedCore.HoldAge`, `CbCheck.Step`). Ceiling still 60.
- Frames, not elapsed time: start-up follows simulate steps, so a slow machine keeps the same slack. One lot alone: unchanged.
- Pre-start and re-cloud rows: still visits. 600 data-object ceiling, household, unknown origin, `CheckReady` (2 passes): unchanged. The save drain does not call this hold.
- The hold is before the replay, so "since the replay ended" does not apply.

## Expected times (inferred from visit counts, not measured)
- 1 lot: 60 steps + 1-2 visits, as before (2-3 s at 20-30 fps).
- 20 lots together, 1-2 visits a frame: offline model 90 to 130 calls (before about 1200), about 3-7 s at 20-30 fps; replay frames may cost more.

## Pre-mortem
- The host may need more than 60 steps to start the scripts of 20 lots: replay runs early, lot short. One lot today has the same 60 steps. Detection: `judge-late`, `ensure-late`, `rc=-21`; `CbEnsureLate` still runs EA's step late but does not replay again.
- A second data object or twin that appears after a check finished is not caught, is saved, shows as a round-trip difference [inferred]. With many lots this window is now larger (checks finish hundreds of steps sooner); with one lot it is as before.
- A parked or frozen check ages too; parked ones are already past the replay.

## Household lots (open, not changed)
- A data object left on a household lot is never destroyed (`CbWbdLateKill` returns 0), so the check waits the whole 600 visits and then finishes `wbd-pending`: the wait buys nothing [read in code; docs/370 §93 says such an object never leaves].
- Seen by the player [inferred]: a sliced page-in keeps the lot hidden until the finish, unless a reader needs it (`sync`) or a household Sim's edge wait hits its cap (5 s / 30 s). Then it is visible but without the finish steps (mailbox/trash, venue, inventories).
- Safe fix proposal: for an exempt lot do not wait for the object (finish with `wbd-pending` at once, still no destroy). No save change. Needs a go.

## Only a game run can prove
Times for 20 lots; that start-ups land within 60 steps (`cloudedborn: judge-late`, `ensure-held` / `ensure-late`, `rc=-21`); no second data object after a finish (`cloudedborn: wbd-late`, `wbd-sweep`, `wbd-pending`, round-trip rows `diff extra WorldBuilderDataObject`).

## Tests (offline)
All pass: cloudedsliced 25/25 mutants (wiring assert for WbdKillDue fails for both reversions), bornensure 42/42, cloudedcensus, cloudedlotjournal, cloudinggates 183/183 core + 29/29 shape. Package built, sha256 f95cfe6f725be47f..., not registered. docs/51 entry not added (no number reserved).
