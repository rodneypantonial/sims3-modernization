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
