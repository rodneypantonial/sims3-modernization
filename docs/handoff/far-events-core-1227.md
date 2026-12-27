# Far events F0a handoff (2026-12-27)

Branch `feature/far-events-core-1227` (dev remote), stacked on `feature/far-events-design-1227` 56bcd0979a. Design: docs/1064 §5.1,
docs/1067 (branch far-events-rest) §3-§5.

## Done
- Interface for F1-F13 (below). All switches default off. `node tools/selftest/farevents/run.ts` passes (run once).
- Reserved: `doc-1064` (row in the main checkout's live reservation file).

## Done since (2026-12-27, second pass)
- Slots reserved (no free block of 100 or 65 left, so five): `fixes-9463` 9463-9512, `fixes-9766` 9766-9805, `fixes-9420` 9420-9459,
  `fixes-6320` 6320-6339, `fixes-6393` 6393-6407. Code and docs/1064 updated. `reserve --at` needs `node --max-old-space-size=8192`
  (hundreds of worktrees) and takes some minutes.
- Rodney's D1-D6 are in `FarEventCore.cs` and docs/1064 §4 (`kD5PromOnlyTiedTeens` is now `kD5BodiesOnlyWhenViewed`).
- The two mutant markers moved from `run.ts` to `FarEvent.cs` (the runner reads markers only from the mutated file):
  `node tools/harness/run-mutants.ts mods/ts3fixes/src/FarEvent.cs --check "node tools/selftest/farevents/run.ts"`, 2 killed with `--dry`,
  so no record was written.
- check-docs-code and `tools/static/check-live-map.ts` pass (1122 hooks, 0 constant gaps).

## Open
1. Package NOT compiled (another worktree's selftest-all was running throughout): `tools/setup/build-fixes.ts` (needs EA assemblies,
   `TS3_REF_DIR` or `game-copy/assemblies`), then `builds.json` row and lane gate.

## F0b part 1 (2026-12-27, third pass)
Done: F0a compiled. `FevBook` (pure, `FarEventCore.cs`): records, idempotent add, claims, lot holds, due list. `FarEvent.cs`:
`FevAdd/Drop/Clear/Claim/Release/HoldLot/Holds/Hh/Claimed/Status`, scan at load and daily, one alarm for the earliest held end.
Switches unchanged (all off). Nothing calls `Hold` / `Resume`, so no event is parked and no `End` can fire yet. Not game tested.
Package `ts3fixes.package.far-events-core-1227-b`.

Left (F0b):
1. View path: `FevOnView` caller on the page-in ring; `Hold` at create / leave; slices (host first, one Sim a frame, at most 20 over
   all events), bodies from far records; `Resume`, `Pose`; reveal; `PagedIn` then drop Ended records; `FevTaking`, `FevRebind`.
2. `FevMoodlet` / `FevMoodletClear` (far record).
3. Consumers: nobody asks `FevHolds` (re-cloud, `EcTick`) or `FevClaimed` (far takes) yet. Lanes F2, F9, F13 must not rely on a
   hold or claim until wired.
4. Agent op `farevents-status` (`FevStatus` exists).
5. `FevHh` reads host, household Sims and selected Sim on the lot, and `HhInvolved`. Adapters must answer `HhInvolved` for a
   household Sim on the way or competing, and `End` must test every Sim it writes.

Hidden lot until ready: not with today's code. `SpiFreeze` (`CloudedSliced.cs`) keeps a sliced page-in hidden, and `SpiPark` holds its
`CbFinish` only during a player pause. Needed: (a) `SpiPark` and `SpiRevealAtUnpause` also keep a lot parked while `FevCore` says it
is staging, with a real-time cap; (b) bodies kept out of sight until the reveal (the parked lot refuses NPC queue / run and has no
footprint, so poses go after the reveal); (c) unit lots, floor starts with `kCloudedSlicedPageIn` off, save / travel flush, sync
reader and edge wait still show the lot at once: those views fall back to "loaded, EA runs it".

## F0b part 2 (2026-12-27, fourth pass)
Done: hold / resume, view staging under the sliced page-in (one Sim a frame, 30 s unpaused ceiling, 20 over all events), reveal,
forced-load abort, taking predicate, moodlets for bodiless Sims (memory only), `farevents-status` (Liveness op), consumers of
holds (re-cloud via `SpiRecloudRefusal`, eventcrowd `EcScan`) and claims (`EcMay`, parked pick, `EcExcl` in `FsExcl`). Compiles;
`tools/selftest/farevents` passes. docs/1064 sections 1-4 now follow design a966f1ae29. 5.1 interface unchanged. Not game tested.

Forced load while staging (save, travel, edge wait, mode): nothing waits. Our built Sims are unhidden in the same tick and stay as
ordinary NPCs, EA's object is still parked in its own stage (the save holds only that), `Resume` runs on the next live unpaused
frame. Adapter rule: the state `Hold` leaves must run on by itself after a load.

Open:
1. Pre-mortem in docs/1064 and the staging smoke queue (write, dry-run only).
2. check-docs-code, refs-resolve, `tools/static/check-live-map.ts`, run-mutants on FarEvent.cs (four new `// mutant:` markers, not dry-run).
3. Design 1.4 not built: retry a failed guest, fill from the `eventcrowd` picker below half, release on look-away or end during
   the build. `FevTaking` has no hook and `FevRebind` no caller (F9). `Hold` happens only at add and the daily scan (no leave path,
   so a lot clouded after the event was added waits for the daily scan).
4. builds.json row for the new package (not registered), lane gate.
Unproven: `Instantiate` position on a lot without footprints; the Model hidden flag keeping a Sim unseen; `FbForget` covering every
path that gives a body back (moodlets); floor, unit and `kCloudedSlicedPageIn`-off views show at once and only `Resume`.

## F0b part 3 (2026-12-27, fifth pass)
Done: retry, eventcrowd filler, lead withdraw, look-away pause, end mid-build, 2 s Hold retry, UTF-8 section signs, F5 no longer needs docs/8605. Details and pre-mortem in docs/1064 §4. 5.1 interface unchanged (added field FevRec.Far, optional StageList argument). farevents selftest ok; run-mutants --dry: FarEvent.cs 10/10, FarEventCore.cs 3/3.
Left: staging smoke queue (needs a lane adapter: no adapter is registered on this branch, so require adapters>=1, held>=1, built>=1 from farevents-status; fail on "farevents: WITHDRAWN" and MISSING); check-docs-code, refs-resolve, check-live-map; lane gate. Older "Left" lists above are superseded.

## F0b part 4 (2026-12-27, sixth pass)
Done: static-staging fixes 1-3, F3 needs (FevAdapter.View, Viewed only near camera, Resume same frame), item 4 not needed. See docs/1064 §4.
Open: forced load shows a partial crowd (docs/1064 §4 OPEN, needs a design choice). Unchecked: EA 1.69, native use of the hidden bit, AttemptToPutInSafeLocation answering in the reveal tick (live).
Note: run-mutants --dry takes over 3 min; stopping it mid-run leaves FarEvent.cs mutated (check the markers, then restore).
Next: builds.json row if missing, lane gate, staging smoke queue once a lane adapter exists.

Item 7 (from lane F13d), OPEN: confirmed in code. `FevBook.Claim` / `HoldLot` (FarEventCore.cs:61, 63) overwrite the end time, so a
shorter renewal cuts a longer claim. They carry no owner, so "same event keeps the later end" needs an owner (event key) on claim and
hold, or a separate extend-only call; `until` 0 must still release at once. Add a FarEventCoreTest case and a run.ts mutant row.
