# Handoff: far rebuild (2026-12-12, stopped at the context cap). WIP: NOT COMPILED, nothing run

Branch `bugfix/far-rebuild-1212` from `bugfix/desim-return-1212` @ec7dd712c. Source: far-sim-p1-1212.md M3, M4, M1. Code: `FarSimRebuild.cs`.

## Written
- M3, `farrebuildunseen` (off): `RebuildNow`, `DsMake` try 1, `UdRsInstantiate`, `UdReinstateLaterTick`, `DrOne`. Only the approach wake and the
  return lists wait (20 s [assumed]), then the least visible spot, logged. Alarm, level, story, liveness, save: no wait. Save try 2 is unchanged.
- M4 part, `clouddesimwake` (off): `Ft4Wake`, `Ft4DueNote`, `FhsAny` also know stub claims. Due alarms only if the description owns them (ageing),
  not the job's: else every removed worker is made in the same frame at work start.
- Elder: EA's day pass sets the alarm again, body or not [verified, AgingManager.DayPassedCallback]; the due-alarm wake makes the body first.
- M1: the comment of `kUnloadDesimFarSave` is corrected.

## NOT done
1. Keep the lot loaded for pregnant and tied NPCs. Plan: switch `clouddesimtied`, in `UdOdd`: `IsPregnant`; `AreRomantic()` with an active household
   member; a `Situation` shared with a household Sim or with `Lot` = its home (guest); a household Sim with a queued `Phone.Call` whose
   `SelectedObjects` name the NPC (none readable = tied). Carried and "household Sim heading there" are covered already. Counter 9305.
2. M1 plan text: far-sim-on-1212d.md (branch feature/far-sim-on-1212, row "B save", fallback (a)) and integration-1212d.md: `unloaddesimfarsave` ON,
   `kDirectSimSave` off. The two new switches are not in `-on` yet.
3. Compile. Check: `Vector3.LengthSqr`, `Vector3 ==`, `SetPosition`, the `GameStates` using, the PatchCounters array size (9308 needed; `FrbAdd` skips
   silently when it is smaller), mixed line endings.
4. householdexempt rows for FarSimRebuild.cs; source pins and mutant markers (only pure cases are written). The unloaddesim pins on
   `DsMake` / `RebuildNow` text may need an update.
5. Repro clouded-desim-return-far-sv: wake by call and elder. `age_up` needs a live Sim, so it cannot age a removed elder; no op for a call was found.
6. PLAN, ledger, index, docs/51 (20 s). No registration, gate or merge.
