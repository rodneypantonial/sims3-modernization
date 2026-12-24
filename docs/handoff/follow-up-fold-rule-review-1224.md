# Handoff: rule-review fixes on the follow-up fold (merge/follow-up-fold-1224, 2026-12-24)

Code and tests only. Nothing built, run or pushed. All five findings handled; base 65a3bb4212.

Commits:
- 10aa36bc4f ten far-Sim switches ON (Instantiator, TUNING_XML, six selftest pins, file headers)
- 989140e1c6 school bus kept at save: driver released and destroyed (`FsbDriverGone`)
- 62c659d9fb scene rows: save or switch off is not a row failure (`ScnSaveFlush`)
- 897b310745 lease clocks restart after a 5 s gap in checks (`FarLeaseCore.Resumed`), plus the selftest follow-up
- this commit: farlease test case moved inside Main, this note

Next:
- Build ts3fixes; run selftests farview, farwalk, farlease, farsceneact, farsceneyard, farschoolbus and cloudinggates; mutants at the fold.
- In game: far-Sim queues whose baseline arms assume these switches OFF (set them explicitly); school bus with a save while a rider is aboard,
  then load; pause and Buy mode with a live lease.
- Open: what `Car.Destroy` does to a Sim still aboard is not read. `FarSceneAct` terrain rows (sea, sand, snow, Sim target) are not built
  (count `stub`); not a switch dependency.

Switch needs (all ON now): farscene needs farview; farsceneact, farscenegroup, farsceneyard and farscenelease need farscene; farscenepacks needs farsceneact.

## Third far-Sim review fixes (2026-12-24, after 95b64da073)

Not built, run or tested. No selftest case or source check added (context cap).

- Fixed: per-record try in F2 (`ScnFrame`), lease (`FlsCheck`) and yard (`YrdWatch`) loops; `ScnStep` hands off a Sim an
  unload take or desim walk holds; `FsReset` flushes the school bus; `FsaObjBool` caches the MethodInfo.
- Save question (read only): no save-loss path found. `DsBeforeSave` lists `sFt4Desc` ids in `SaveMake`; a Sim still
  "going" reads as no Sim, try 1 of `DsMake` can fail on it, `DsBuild` waits a tick, try 2 builds. Assumes `CanYield()`.
  Takes with no home stay bodiless by design (`DsDecide` odd).
- Left: `VwReset` clears `sScnL` without showing (new world only, by code reading); `FsgFrame`, `ScnTry`, `FsaSweep` and
  `FsaWatch` share the frame's try; a throw in `ScnMove`/`FsgMove` is covered by the cast's `finally`.
- Next: build ts3fixes; selftests farview, farlease, farsceneact, farsceneyard, farschoolbus, cloudinggates; add the
  source checks; in game: save and switch-off with hidden scene Sims and a live bus.
