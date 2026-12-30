# on-proof-lines-1231 (branch test/on-proof-lines-1231, from 0b0fabfad7; NOT RUN in game, not pushed)

Added: `recloud stage=ids-walk` and `recloud in lot= ... state=(equal|differs) fields=N` to the bp jobs of
recloud-commit-savematrix-rerun1-1230-ea and stereo-keep-savematrix-rerun3-1230-ea (both already ran 12-30;
copy the two lines into the next release save matrix).

Not added:
- LotRepair: already required in all lot-repair jobs (`save-guard: repaired lot=...`, CloudedSaveGuard.cs:735).
- SeparateSave: no matrix step reaches it. `carried=` belongs to CarrySave, always 0 while CarrySaveArmed=0 (clouded.cpp:5216).
- SaveComplete / SliceSaveComplete: `go queued` is a harness op answer (CloudedSaveAll.cs:194); no save matrix log has
  any `clouded-savecomplete:` line. The product line `clouded-savecomplete: lots=[1-9]` shows in release-0-trip-smoke
  logs (branch bugfix/trip-pagein-1230) and save-join: require it there.
- SavePageInFirst: no line of its own. SaveLoad: matrix logs show native `SaveLoad=0`, so `global alarms back` cannot appear.
- RecordSkip: only the install line; needs a job with a failing record. FarRoute: no line in code.
- Homes, NpcCancel: matrix runs with `cloudedrecloudauto=off`; need an auto-trigger job.
- TravelHold, TravelHoldTraveler: release-0-trip queues are not in this base (bugfix/trip-pagein-1230); not analysed.
