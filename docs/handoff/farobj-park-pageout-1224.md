# Far-object park before page-out, teleport gate career rule (2026-12-24)

Branch `bugfix/farobj-park-pageout-1224` from 56d6214f23. Not pushed, nothing built or run.

Done:
- `26d99e803a` park ends before page-out (`FarEndParkForPageOut`, FarObj.cs; called in `RcOut`, CloudedFrozenPageOut.cs).
- `b779802ab4` `TgFarRule` asks `FbpCareerOk(d, true)`.

Review fixes (on dab150d535; nothing built or run):
- `603071fbea` apply behind `RcEntryRefusal`, refusal leaves via CiOutEnd + UhRefused.
- `6e8fe2d4c2` throwing callback keeps its timer (Take no longer removes it), other rows go on.
- `acab4b222d` teleport gate: `LgTakeExclPeek` + `!DhKeeps`.
- `7a8657e7ea` `FarSaveFlush` in `SaveTravelHook`.

Open:
- Build ts3fixes; selftests `farobj`, `tpgate`, `hookbodies` (SaveTravelHook body changed), `frozenpageout`, `recloud`.
- NOT WRITTEN: queue `farobj-park-then-cloud` (context cap). After the existing farobj-apply jobs: park objects on a far lot
  (FarApplyCheck "seed"), let sim time pass, re-cloud the lot, page it in, compare food/dish/trash state and timers (aged once
  per step, farobjApplyDiff 0, fallback 0). Must FAIL or read HOLLOW when parked rows = 0. Not armed.
- Game: then `farobj-apply-save`, `farobj-park-save`, a travel save with a parked lot, a police/medical queued trip to a clouded venue.
- Not checked: `SaveTravelHook` also skips `FpSaveFlush` (farsimt3 parked Sims); same gap likely.
- [inferred] No next due after a failed first call: the timer is re-armed 60 sim min ahead.
- Fix ledger and doc status not updated.
