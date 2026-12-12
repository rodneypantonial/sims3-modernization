# Far-Sim timed moodlet rule (2026-12-12, WIP)

Branch `feature/far-buff-rule-1212` from `bugfix/far-search-1212` @e91ac1b7c. Switch `farsimbuffs` (off).
**Written only: not compiled, no selftest, no game run.** The agent stopped at the context cap.

- **EA [verified, read]:** `Sim.Dispose` removes every moodlet (`OnRemoval` runs) and the description keeps none, so they are lost. A save
  keeps them only inside the live Sim. EA's travel path (`SimDescription.TravelBuffs`, not persisted, and `BuffManager.LoadBuffsFromTravel`)
  puts instances back. A T3 park needs nothing: the first `Autonomy.Update` takes off the whole gap.
- **Rule** (`FarBuffCore.cs`, game side `FarBuff.cs`): carried when the buff class overrides none of OnTimeout, OnRemoval, OnAddition,
  OnPostAddition and the instance class overrides neither OnTimeOutUpdated nor Dispose. Endless or unreadable = refused. Of 422 EA buff
  classes 250 override the end and 77 only OnAddition [counted, text scan]. Moodlets with no class of their own are plain.
- **Put back** in `Ft4Ops.Forget`: our rebuild, a build by EA, the flush before a save. With `unloaddesimfarsave` a kept take is not
  rebuilt: its moodlets come back in the session, but that save does not have them (the unload stub loses them today as well).
- **Careers stay refused** (comment at `Ft4CareerOk`): farcareer removes the docs/349 C-a alarm, but the end of a running beeper page is an
  alarm on the Sim. It dies with the Sim, `mPunishForMissingWork` stays set and `HoursUntilWork` is 0 for good [verified, read].
  Next step if wanted: refuse only while a page runs (flag by reflection, unknown = refuse).
- **Counters 9289-9294** (inside the reserved `fixes-9256` range): saved (switch off: would be saved), refused for an end effect, refused
  other, put back, ran out while away, errors. Counted per offered take, not per Sim.

## To do
1. Known compile error: `FarSimWho.cs` uses `FM.XTimedBuff` without the alias; change it to `FW.kBuff`. Then compile
   (`tools/setup/build-fixes.ts`) and check that the game's Mono runs `Type.GetMethod(...).DeclaringType` as used in `FbOverrides`.
2. `tools/selftest/farsimbuffs/` (run.ts as in `farsimring`, one test file for `FarBuffCore.cs`). The mutant markers are in the core.
   Cases: untimed, plain, unknown, end effect, other effect, endless, NaN; refuse with the switch on and off; minutes left at the take,
   paused, at the go-live, ran out.
3. No scope line was changed (`FsExcl` asks household, selected and unknown scope first), so no new `householdexempt` row; run that selftest.
4. Repro: an NPC with a plain moodlet goes far and returns, minutes left = before minus time away; one with an end effect is refused.
5. `farcensus` (`bugfix/far-tpgate-1212`, that branch was not edited): compute the far answer twice per Sim, read-only: as now, and with
   the timed buff fact replaced by `FarBuffCore.Refuse(FbClass(s), true)`. Pass on/off as an argument, do not flip the switch. Print
   `far-old`, `far-new`, `buff-end`, `buff-other`. The tie rule is asked after the buff, so a Sim the new rule lets through must still pass it.
6. Mutant run, full selftest-all, PLAN.md, fix ledger, docs/index.md, docs/51.

## Open
- Untimed moodlets (count -1) and delayed ones are lost at a take, as before. `mStartTime` restarts, as in EA's travel.
- Instance classes may hold references to objects of the old Sim [inferred harmless: EA saves them too].
