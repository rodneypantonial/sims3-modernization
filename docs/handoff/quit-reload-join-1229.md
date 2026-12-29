# Handoff: quit-reload-join-1229 (2026-12-30)

Done, head 76ee20c322 (pushed to dev): a save after a skip places the skipped Sims first (docs/12389, last section), default ON, state-read failure logged. EA 1.69 and Steam compile; hhaudit PASS; 4 new mutants killed by hand.

Open:
- Game run needed, queue NOT written: the new build hooks `LoadSaveManager.SaveGame` and `SaveTravel`. Needs build rows (`ts3fixes.package.*`, EA and Steam) and a save-and-quit plus reload job on them (the Steam release condition runs savequit-on, travel-off, travel-on repinned to these builds cover it). Check the log for `why=noguard` (patch refused) and load the save once.
- Merge into `merge/clouding-final-1229` is still to do by the merger.
