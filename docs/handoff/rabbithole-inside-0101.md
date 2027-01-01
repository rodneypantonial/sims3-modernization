# rabbithole-inside-0101 (2027-01-01)

Branch `test/rabbithole-inside-0101` from `merge/rabbithole-join-0101` @ 96edc77292. NOT RUN in game.

## Built
- Agent op `rh_inside {mode: snap|check, lot, skip}` (`RhInsideHandlers.cs`). Lines:
  `rh_inside snap sims=N` / `rh_inside check sims=N same= shiftend= left= lost= changed= restarted= new=`, then per Sim
  `rh_inside sim=0x.. lot=0x.. interaction=TYPE target=0x.. start=TICKS hh=0|1 verdict=seen|same|shiftend|left|lost|changed|restarted`.
- Start time = `InteractionInstance.InteractionStartedAt`, set in `StartInteraction` [verified, IL 1.69]. No remaining time.
- shiftend: work or school interaction (`ICountsAsWorking`) and neither career `ShouldBeAtWork()`. EA stores no visit end:
  a visitor who left the hole is `left` (not judged, never a FAIL); a visitor still inside with another or no interaction fails.
- `rhcloud-inside-day` checks with the lot out and back; `-eject` after the hold and after page-in (ejected NPC skipped);
  new `rhcloud-inside-household-sv-0101` and its queue job.

## Checks
- ts3agent compiles against 1.69 and 1.67 refs. test-audit `--at write`: no J, four V unregistered OPEN pins.
- `fix-repro-check`: 2 FAIL, both `pw-stuck-save-sv` (not touched). `interaction-sweep-report` / `fixes-require` self-checks
  fail on the same two and on "entries after the sweep-* block" (base already has such entries).
- Queue dry run: refused, OPEN pins missing.

## Not done
- No selftest-all, gate or game run. The new op is not in the ts3agent README.
- Verdict rules: `RhInsideCore.cs`, `tools/selftest/rhinside` (13 mutants). `new=` = Sims inside now but not in the snap (not judged).
- `new=` Sims are not judged (`recloud-rhwho` still counts them).

## Queue audit fixes (2027-01-01)
- Chain `tools/harness/chains/release-0101-17.sh`: rhcloud-smoke, cityhall-on, inside-day, inside-eject, inside-household, auto; 197 planned min; stops on FAIL and HOLLOW. cityhall-off by hand only.
- Step limit: logForbid in every job; stage=done required except smoke and household. Page-in has no log limit line of its own; queue.ts's clouding-step 200 ms verdict covers page-in.
- Forced ops use the play code (RcStep, RcOut sliced) with other per-step budgets: trigger jobs 1 ms (RecloudTriggerCore.kSliceUs), forced ops 5 ms. Only rhcloud-auto runs the trigger's budget and gates.
- Not done: item 7 (rabbit hole type of the chosen lot): no cheap agent op proven to print it.
- The second-lot count compares `rhsnap holes N` before the take-out and after the page-in.
- `pw-stuck-save-sv` fails fix-repro-check and fixes-require from the old base; interaction-sweep-report refuses entries after the sweep-* block (also the base).
- Not run: queue-wiring/repro-wiring selftests, selftest-all, gate, game.
