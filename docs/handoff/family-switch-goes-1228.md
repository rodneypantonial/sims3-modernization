# Family switch always goes (2026-12-28, branch bugfix/family-switch-goes-1228, base a98043815)

Review findings on the release build. Not compiled, not run in game, no gate, no push.

## 1. Refusals (CloudedFamilySwitch.cs)
- Done: stuck save (10 min) now copies the loaded save (`SgCopyLoaded("switch-stuck")`), warns, switches. Unchecked: whether
  native KeepFrom / op 19 works while a save is still running; what EA's switch does beside a running save.
- Done: a failed dialog now warns and switches (both Edit Town and picker, shared `FsAsk`).
- Kept: nobody placeable. [verified, EA 1.69 IL] `BinCommon.ActivateSim` returns null with no member Sim, and
  `PlayFlowModel.ActivateSimScreenMaskedFuncFromHousehold` then calls `get_LotCurrent` on it, after `ExitEditTown` has already
  left Edit Town and `PrepareToBecomeActiveHousehold` ran. So the switch cannot be carried out. This is "cannot", not strictly
  the unloadable-save exception; main agent to accept or ask for a wider last-resort placement (away / role members).
- Open: the catch-all throw in `FsMayLeave` and `PpWaitThenPlay` (and the inline pick) still refuses with "Something went
  wrong". Not listed in the finding; `tools/selftest/playpick/run.ts` asserts it. Under the standing rule it should go on
  when `FsBodyThere(lot)` is true.
- Stale: docs/handoff/family-switch-1227.md behaviour table ("Save started during the wait: stay").

## 2. FsPlaceOne and docs/1024: not done
docs/1024 has no row. Proposed row: the player picked this family; only members without a body get one (nothing that exists
is moved), as EA's own switch needs. Check `Instantiate` callers against EA's placement first, then add the row and keep the
comment. A member without a body is created, not teleported.

## 3. SaveOwnCore.Out, running entry: no code change
docs/1070 "Known limits" accepts it: a running or in-transition `RhHhWaitWork` / `HsHelmHandOff` stays in the file, because
the saved task stack holds our frames and EA's interaction does not exist yet. Counted as `running-left=`. Load without the
mod: task dropped, Sim reset, save loads [docs/1070; inferred, not run].

## 4. Saved switch task: comment added at `FsDefer`.

## Tests
playpick (31/31 mutants; 2 new source mutants for 1) and switchdialog OK. Both were fixed for test drift: playpick's yield
regex did not know `SaveSleep` (it failed on the base too), switchdialog's regex took the first `return name +` string.

## Left
Compile ts3fixes 1.67 and 1.69 (wait for no csc); run saveown, householdexempt, saveaudit suites; full selftest.
Edit helper left outside the repo: C:/ts3wt/family-switch-goes-1228-edit.mjs (safe to delete).
