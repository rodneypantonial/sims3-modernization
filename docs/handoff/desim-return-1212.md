# Handoff: desim return (2026-12-12, context cap). Code written, NOT COMPILED, NO CHECK RUN

Branch `bugfix/desim-return-1212` from `merge/integration-1212d` @e8593fa72. Design: docs/handoff/liveness-release-gate-1212.md sec. 5.

## Built (mods/ts3fixes/src)
- `DesimReturn.cs` (new), pure rules `RetClaim` / `RetStep` in `UnloadDesimCore.cs`. Both switches default OFF in code and TUNING_XML.
- `kCloudedDesimReturn` (`clouddesimreturn`): claims (`sDs`) whose Sim is gone go on `sUdRsLater`; `DrTick` replaces `UdReinstateLaterTick`:
  one make per second, oldest first, entry point unseen, home not being clouded or queued, no save, not paused. 3 tries, 10 s apart
  [assumed], then "gave up": the claim stays, so the next save or load still makes it.
- `kCloudedHomesKeepOccupied` (`clouddesimkeep`): `KoHold` in `RcOutIter` (second pass, save-complete, in-play trigger) and in `HlStep`
  before a houseboat unit op. Harness re-clouds are not asked. An out home with a waiting resident pages in, one per 10 s [assumed].
- A Sim EA made ends the claim (`DsBuilt`); the make needs `CreatedSim == null`. Household, selected, unknown: `UdRsDecide` -> `IsPlayerDesc`.
- Counters 9248-9255 (reserved `fixes-9248`): removed, returned, by others, waiting (gauge), gave up, load entries made, home page-ins,
  homes kept. Log line `desimreturn: removed= back= other= gone= waiting= ...` when a value changes; harness op `cloudedborn desimreturn`.
  Per world: removed = back + other + gone (Sims with a home only).

## Point 3: yes [verified in code]
`UdLive` -> `ClearArea(clouded: true)` fades the Sim, counts it as "desim in flight", returns false; `UdLive` then gives the must-load
reason and `CbStep` pages the lot in, without its resident. With `clouddesimreturn` on, `ClearArea` removes nobody on a lot that is
already out; the lot pages in as before, with the Sim.

## Saves [read in code, not run]
No mod data. The claims are memory only. `DsBeforeSave` makes every claim (or direct save arms it) before EA writes, also one that gave up:
the file holds the same Sims as today. After a carry save `DsResumeTick` removes the Sims of out homes again, as today; they then wait again.

## Left, in this order
1. When a game job of 0.36.348-int1212c runs: compile (does the build take the new file by itself?), then fix compile errors.
2. Selftest `tools/selftest/unloaddesim`: cases for RetClaim, RetStep, RetName; shape pins (DrTick in UdTick, KoHold after RtNpcHold, the
   `clouded && touch.Count > 0 && DrOn()` line before the hand-off, both defaults off); mutants: scope drop, busy, unseen, rate, tries,
   listed, far, keep. The old pin `d.VirtualLotHome != null ? ...` still matches. Check recloudtrigger, savecomplete, hbdock pins.
3. `householdexempt/sites.json`: rows for the new `DesimReturn.cs` lines (`DrReturnable`, `UdRsDecide(d, home)`).
4. Sunset Valley repro: force a re-cloud of one loaded community lot with an unseen visitor whose home is loaded; require removed >= 1,
   back = removed, gone = 0, name live once, home loaded; save, reload, same residents. Forbid `household-touched`.
   Second case: second pass with a resident at home gives `homes-kept` >= 1.
5. Queue draft `tools/harness/queues/desim-return-1212.json`: placeholder pins, `gateBranch`, regexCases, expectFail control with both off.
6. Packages: add `kCloudedDesimReturn=true,kCloudedHomesKeepOccupied=true` to the `--on` list of the 1212d `-on` package
   (docs/handoff/integration-1212d.md, package step); `-homes` and `-noauto` build on it. The standard package stays off.
7. PLAN.md, fix ledger, docs/index.md, docs/registry.md slot text, docs/51 (assumed values), static review, gate.

## Pre-mortem
- Many waiting residents after a load: homes page in one per 10 s; a save-load deferred home pages in in one call (a hitch).
- A home the camera looks at all the time keeps its resident waiting (`wait-seen`).
- A resident who waits while away (boarding school) keeps its home loaded.
- How many homes fewer cloud: UNKNOWN. Nothing counted it; read `homes-kept` and the second-pass "fed=" line in the first run.
