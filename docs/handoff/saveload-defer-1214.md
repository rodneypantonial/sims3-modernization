# Save-load deferral undone by EA's placeholders (2026-12-14)

Branch `bugfix/saveload-defer-1214` from `merge/savemark-1214` 43f4851d4. Job `sv-mbx-smoke`, EA 1.69, set savemark-1214b-ea169.

- Save and mark worked: `defer-list-written lots=11 ... nhd=386f9ff107a1728f` (the run of 12-13 had nhd=0 and `defer list dropped`), then
  `defer-match yes ... deferred=11` and `hold lots 11 objects 115` at the load [verified, ts3native.log].
- EA's world start then ran `Lot.EnsureLotObjects` on the empty deferred lots and made a mailbox and a trash can. The create
  detector (`CloudedCreate.cs`, `CdPageOne`) took them for a foreign object: 11 of 11 lots paged in, `why=clouded-create`
  [verified]. `household deferred 0 of 0` follows. The EA run `sv-saveload-ea` of 12-12 has the same counts (0 of 0, 11).
- `CdPageOne` runs before the pause check, so an earlier pause in the repro does not help.
- Fix: a deferred lot with no household that holds only EA's placeholders (and ponds) is not paged in by the detector.
  `CbClearEnsure` removes them before the real page-in, as before. Any other object still pages the lot in.
- Same code on Steam (managed, shared) [inferred for Steam, no Steam log read] and on `feature/chain-lots-1214` (same line).

Open: the fix has not run in the game. All 11 lots of this save hold 2 objects only, so the job does not test a furnished home.
Placeholders now stay on the lot for minutes instead of one frame: save 2 and the `pairs` steps of the smoke check that.

Next: build only the fixes package as `game-copy/ts3fixes.package.savedefer-1214-ea169` (native, ini and agent stay savemark-1214b),
register it in docs/data/builds.json, gate run, then queue `save-savedefer-1214-ea` (smoke first, then the other four).
