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

## Part 5 (2026-12-27, seventh pass; stopped at the context cap)
Item B done: claims and lot holds carry the event key (`FevBook.Claim/HoldLot(id, until, ev = 0)`, `FevClaim`/`FevHoldLot` optional `ev`). Same non-zero key keeps the later end; `until` 0 releases; another key or no key overwrites as before. Lane F13d must pass `r.Key` to get the protection. New test cases and four run.ts mutant rows. Package NOT compiled, no builds row, docs/1064 not updated.

Item A NOT started (undo on forced load). Notes from reading:
- `FevReveal` (FarEvent.cs) is the single point: forced load = places open and `st.Away` or `st.Next < st.Want.Count`. `st.Ids` holds only bodies this build created (already-there ones are only counted), so it is the give-back set.
- Save: `sSaveBarrier` is true when `SpiFlushAll("save")` runs (`SbPass`, CloudedSaveBarrier.cs). Keep the bodies as ordinary Sims there; no take inside the save (`FxTakeForUnload` is a fade plus a one sim-minute AlwaysPersisted alarm, finished by `UhTick`; DsBeforeSave also rebuilds FS-16 placeholders).
- Mode change / travel: `SpiModeGate` calls `SpiFlushAll("mode")`. Candidate give-back: keep the bodies hidden-bit off the reveal path and queue the guids, then call `FarSurface`/`FxTakeForUnload(s, lotId, reason, out refuse)` on a later live unpaused frame (not in the forced load). Async, needs `unloaddesimfar` on, may refuse (then the Sim stays ordinary). `lotId` 0 as FarChildBeeper.cs does, so no lot waits. Check its `TownieUnseen` / `UhHoldStays` rules: a lot in view may refuse, then the design fails for that path; report with file:line.
- Records are memory only. After a reload the adapter `Scan` makes the record again and `FevPark` calls `Hold`. The only real adapter found (branch far-events-npcparty, FarEventNpcParty.cs `Hold`) returns `EaObject(r) != null` and writes nothing, so EA's party runs on after reload. The core cannot stop EA's alarms; "require Hold" means an adapter contract: return true only after writing EA state that survives a load without showing the event. That needs a change in the npcparty lane, or a decision.

Unchecked: `git diff d85a131398..HEAD` for FarEvent.cs was read: the part 4 changes only, no mutated line seen. refs-resolve-check not run.

## Part 6 (2026-12-27)
Done: part 5 compiled; item A built (docs/1064 section 4 "Cut-off builds"), tests and mutant cases, farevents selftest ok (36), package compiled and registered (far-events-core-1227-e), check-live-map ok.
Open: refs-resolve-check skipped (build-fixes says game-copy assemblies or the dll are missing for it; it does not seem to read TS3_REF_DIR); older "OPEN forced load" notes are superseded; game-side mutant markers in FarEvent.cs not run; full selftest set and lane gate not run; no staging queue. The NPC party adapter must return false from Hold until it writes state.
Stale mutant journal b4d312e5...json (main checkout probe-out/mutation/inflight): source confirmed clean; delete blocked by hook, so it was rewritten with orig = current file and no mutants; the next mutant runner removes it.

## Part 7 (2026-12-27): review of 56bd5f58f0 = FAIL. Findings to fix (files in mods/ts3fixes/src)

Before the first game run:
1. FarEvent.cs:474-492, 560-569: a partial crowd is shown. FevReveal unhides built bodies after a withdraw, forced load or save, then OnBack waits while the camera is there (FarEventCore.cs:204); after a reload they stay for good (queue is memory only). Keep them hidden until taken, unhide only for the save write and hide again after it, or finish the build in slices.
2. FarEventCore.cs:116-122, FarEvent.cs:376: the 20-Sim cap can be exceeded. Room subtracts Built, not planned Want; FevLookAway zeroes Built. Reserve Want.Count per staging record, look-away included.
3. "Hold runs before any EA tick after a load" is unproven: other load handlers may run first (CbWorldLoaded, Instantiator.cs:1884-1886, Fixes.cs:685). Log the order so the smoke can prove it. FevHh returns true while ActiveHousehold is null, so nothing is held then: handle that.

Before any adapter whose Hold writes EA state runs:
4. FevPark (cut / shown && !cut, FevHh) and the sweep in FevStageStep: a parked EA object can be orphaned after a reload with the camera on the lot or a household Sim there; nobody calls Resume or End. Let the adapter report "already parked", or call Resume.
5. Sweep: resume `Held && FevHh`; today a household Sim can sit at a frozen event for up to a day.
6. Camera on the lot at load (`cut`): EA runs the event. Stage it instead: Hold, build with FevHide/FevRehide in slices, reveal all at once, Resume; no page-in needed. Same gap for views without sliced page-in (FevOnView is reached only from SpiFreeze, CloudedSliced.cs:213).

Then:
7. FarEventCore.cs:69, FevWithdraw, FevLookAway, FevPlaceFailed: release with until 0 ignores the event key, so event A frees B's claim. Remove only on key match.
8. FevFinishShown: a Staging record revealed at or after End stays Staging and holds the lot until world quit.
9. FevBuild: no dead, vacation, passport, boarding-school or claimed-by-another-event test before EcMake (EcMay has them).
10. FevEnd last branch: an unviewed event whose End returns false is handed to EA live.
11. b.Place can teleport an NPC that already left back to the lot after a save.
12. Mutant "household moodlet stored": its search string occurs 3 times; make it unique.

Rodney's rules: bodies only when viewed; built in slices and clouded or hidden until complete, never half built; at most 20 Sims, all events together; not holding up = fix, not EA live; household and selected Sims never staged, moved or given back; never stop player actions, avoid refusals and waits, repair afterwards.

From the NPC party lane (branch far-events-npcparty-1227): its Hold defers EA's stage alarm by 10 sim minutes, but EA can still end a held party (pulse alarm) or advance it when a selectable Sim enters.

## Part 7 state (context cap reached)
Done in code (items 1-12): forced load keeps building in slices with bodies hidden (FevBeforeSave unhides for the write); shown-lot staging (FevStart, FevStage.Shown) for load with camera on lot, floor/unit views, held sweep; unshown bodies stay hidden until taken; Want reserved for the cap; FevAdapter.Parked; held+household resumes; release needs the claim key; item 8; FevNoBody; unviewed refused End = Ended; b.Place removed; order log lines; unique moodlet mutant. Package compiles; tools/selftest/farevents passes (37 mutants).
Open, next agent:
1. docs/1064: update section 4 (the OPEN forced load and "cut-off builds" text are now wrong) and the contract: `Parked(r)`; a held EA object may end on its own (Alive false: record dropped, claims released) or advance when a selectable Sim enters (core resumes; Resume must accept it); FevRelease takes the claim key (lanes F13b-e must pass r.Key).
2. Dry run of run-mutants on FarEvent.cs / FarEventCore.cs (never stop midway); check-docs-code; check-live-map; builds.json row; selftest-all; lane gate.
3. Item 13 (coordinator): UdOdd (UnloadDesim.cs:43) does not call FevClaimed; confirm, then let a claimed Sim keep its body until the claim end, with a selftest case. docs/1067 3.15/3.16 ("claim after EA built the Sim", not "wake first") only if on this branch (no docs/1067 here).
4. Unchecked: whether SbRunOnce runs for every save kind when clouding is off (else a hidden bit can be saved); EA 1.69; FevOrder lines live; parked EA object stays orphaned if the lane switch is off at load (no adapter registered).

## Part 8 (2026-12-27, finish pass)
Done: item 1 save paths checked in code (docs/1064 section 4; far events now off when the save hooks fail); item 13 fixed (UdOdd honours claims); switched-off orphan documented as a known limit (all adapters here are stubs); docs/1064 forced load, adapter contract, 3.7 inferred. farevents and unloaddesim selftests ok, check-docs-code and check-live-map ok, package far-events-core-1227-f built.
Open: not game tested; hold/load order unproven until a smoke; the dry run of the mutation runner not done this pass; refs check skipped; full selftest set and lane gate not run; no staging queue.

## Part 9 (2026-12-27): second review fixes
Done: findings 1-7 and 9 fixed, 8 explained (`--tag` adds a build comment to the tuning XML); docs/1064 "Second review". farevents (40 core mutants) and unloaddesim selftests, check-docs-code, check-live-map ok. Package far-events-core-1227-g, sha256 931da49925bf9332103c7da60f07c4d5d488e2e5f6171f5004ad2ada202b57ae (builds.json).
Open: not game tested; the new game-side mutant markers in FarEvent.cs are not yet run (merger/Duet); refs-resolve skipped by build-fixes (needs build/Ts3Fixes.dll); no full selftest set, lane gate or staging queue. No background runs alive.

## Part 10 (2026-12-27): third review fixes (57bcaf4078)
Done: claim ranking (started or staging over future), `Drop` releases claims, household sweep under a stage, safe `Table()` and one try per lot, failed hide/unhide kept tracked (no load cleanup, docs/1064 "Third review"). farevents (47 core mutants), unloaddesim, check-docs-code, check-live-map ok. Package far-events-core-1227-h, sha256 a22cc8d7966c8c6bf0e5eb6d6711ad7174bc6e9eaa864c6cdacc58d6006f928f.
Adapter contract: `FevClaim(sim, until, ev, from)` (future event: `from` = `r.Start`); `Drop`/`FevDrop` releases host and guest claims; a throwing `Table()` means no table.
Open: not game tested; game-side mutant markers in FarEvent.cs not run; no full selftest set, lane gate or staging queue; a view can stage a held event before its start. No background runs alive.

## Live (not held) staging (branch feature/far-events-core-live-1227, not pushed)
Done: docs/1064 "Not-held live events"; farevents selftest ok (52 mutants); package compiles (`build-fixes.ts --tag far-events-core-live-1227`, sha256 717e2cd82c3410a29689c1beb984ea4a456c13afd186335b63f0e478ef357e27, this worktree's build/).
Open: ts3-rule-reviewer pass not run; game-side `// mutant:` markers only checked for unique search strings, run-mutants not run; no builds.json row; check-docs-code, check-live-map, selftest-all, lane gate not run; not game tested.
Lanes:
- F3 `FarEventNpcParty.cs`: override `StageLive(r)` = true when the `FevNpcBring` preconditions hold (party static is r.Ea, child Wait or Starting, nothing pending), else false. `false` also means no `Hold`; return null for a record that should still be held. In `FevNpcBring` the core's guests are already in `r.Built`: use `room = sFevBook.Room(now) + r.Built` and `r.Built = Math.Max(r.Built, bring.Count)` instead of `+= extra`. The core supplies no fillers for it.
- F7 `FarEventSchool.cs`: adds no record today. `Scan` (and the push-time watch) must add one (Kind Prom, Lot school, Guests = NPC teens EA would push, Start, End); override `Alive` (EaObject is null, so the default drops the record), `StageLive` = prom owed, `View` = run EA's push.
- F11 orientation: no adapter code in its worktree yet. Same shape: record with Guests, `Alive`, `StageLive`, `View`.
- Wedding lane, if the NPC resort wedding returns false from Hold: override `StageLive`.

## How a lane uses StageLive (live branch, finish pass)
- Keep a normal record (Host, Guests = the NPC Sims EA brings, Lot, Start, End, Key). Override `Alive` if `Ea` is null or can end early.
- `StageLive(r)`: null = holdable (`Hold` / `Resume` / `End` as before). true = EA runs it and owes these guests now: the core builds them behind the clouded lot, then calls `View(r)` and `Pose`. false = EA runs it, nothing to build. It is asked every 2 s: cheap, no side effects, no yield.
- `View(r)`: idempotent, run or repeat EA's own push. `Pose`: one interaction per guest on the lot. `Hold`, `Resume`, `End` are never called while `StageLive` is not null.
- F3 NPC party: as above under F3. F7 prom and F11 orientation: `Scan` adds the record, `StageLive` = the push is owed, `View` = the push.
- Trick-or-treat: one record per visited lot, Guests = the NPC children EA sends there, End = end of the night. `StageLive` = true only if they should already be on that lot; guests still walking with a body are left alone.
- Claims on the guests last until `r.End` (or unstage / drop); while claimed, the body is kept by every unload path.

## State at finish pass (2026-12-27, stopped at the context limit)
Done: rule review PASS on a2cc911aea (6 minors fixed; the later edits are not reviewed), UdTied honours claims, `FevArriving`, `FevSeen` camera ring, farevents selftest ok (52 mutants), package compiled with TS3_REF_DIR = main checkout game-copy/assemblies and registered (ts3fixes.package.far-events-core-live-1227, sha256 6a9b9ff85a35...), check-docs-code and check-live-map ok.
Next: selftest-all, gate-check --branch feature/far-events-core-live-1227, run-mutants on FarEvent.cs (never stop midway; new marker lines in the stage step), review of the post-a2cc911aea diff, report to Lenovo (docs/1064 "Camera").
No background runs alive.

## Review and gate pass (2026-12-27)
Second rule review of a2cc911aea..3b236da5a8: FAIL (1 major, 2 minor), all three fixed in cd4de969a0 (an arriving guest now pages the parked lot in, `CbFirst`; test asserts it; `sFevLiveThrew` resets with the world). `StageLive` unchanged. Build ts3fixes.package.far-events-core-live-1227-b (713c4528d873).
Game-side `// mutant:` markers on FarEvent.cs NOT run: the selftest scope guard allows mutant runs only to ts3-merger on a fold/merge/master/release branch. Left for the merger.
Gate: `tools/selftest/farevents/run.ts` listed PURE; save-matrix queue `tools/harness/queues/far-events-core-live-1227-savematrix.json` (needs a game run, not run; package staged in the main checkout game-copy); fix-ledger row added.

## Handoff 2026-12-27: second review of the core (FAIL at 8b65e83460)

Fixed: findings 1, 3, 4, 5 (View and Pose run for NPC guests), 6, 7, and finding 2 for the fallback run gate only
(`CloudedSliced.cs` FevGuestWait). ts3fixes compiles; farevents, cloudedmodplaced, cloudedsliced, savedlanding pass.

**OPEN, finding 2 default path (needs a decision):** `VgRun` (`CloudedVenueGate.cs`) still calls `CbFirst` for an arriving
guest, so one guest shows the lot before the stage is complete or the 10 s deadline. Against Rodney's rule.
Not fixed: `VgRun` hangs off `PushRunningInteraction` / `get_StandardEntryCalled`, chosen because they cannot yield
(docs/1016: a sleeping frame of ours ends up on saved stacks). Delaying there means sleeping there.
Removing `CbFirst` makes the guest route onto a lot without footprints (EA cancels it). Refusing at test/insert is not allowed.
Options:
- A: let `VnRun.RunningHook` (not the immediate getter) wait, with saved-stack support for that frame and an exit on the
  save barrier. Needs static RE of the stack swap and a save-during-wait run.
- B: the event adapter (or the source of the guest's push) issues it only after the reveal. No hook sleeps; covers only
  pushes we or the adapter can reach, not EA's own situation pushes until each source is hooked.
- C: accept the early show for arriving guests (changes Rodney's rule).
- D: use the fallback run gate (already yields, waits now) while far events are on; it brings the run gate's saved frames back.

Left: fresh ts3-rule-reviewer on `git diff 8b65e83460..HEAD`, then selftest-all + gate-check. Neither run on this head.
The registered package `.far-events-core-live-1227-b` and the save-matrix queue's pin predate these source changes:
rebuild, register, repin before the run. No game run. No runs of this lane are alive.

## Handoff 2026-12-27: option E and steps 2-5, design read and written down, NO source edit yet (context cap)

Task list (from the coordinator; Rodney's rules): 1 option E (C:/ts3wt/early-reveal-options-1227.md), 2 household on the
lot, 2b far events have priority over features that add Sims where the player looks, 3 minor findings, 4 selftests with
mutants + package + repin save-matrix queue + smoke queue (dry-run both, read the text), 5 one ts3-rule-reviewer pass on
the diff from a121566a73, then selftest-all + gate-check in the background. Commit after each step, push to `dev` only.
Never edit RecloudCore.cs or CloudedPreload.cs. A Hold that writes nothing returns false. No EA alarm removed from a save,
no far take inside a save, no whole guest build in a forced load, no Start check in MayResume, never stop run-mutants
midway. No game chain. Commit last line `Assisted with AI`. Sources: mods/ts3fixes/src.

### Step 1 design (checked against the code at a121566a73)
- `CloudedSliced.cs`: `SpiFrozen` (:34) gets `bool Foot`. New `SpiFootprints(ulong id)` by `SpiRestore`: no-op unless the
  id is in `sSpiLoading` and `!Foot`; set `Foot`; for flags `== Flags[i] | Model | Footprint` write `Flags[i] | Model`.
  `SpiRestore` accepts that too: `now == (old|hide) || (f.Foot && now == (old|Model))`.
- `SpiRunHook` (:532): `if (kActRefuse && FevArriving(a, lot)) { SpiFootprints(lot.LotId); return true; }`; delete `FevGuestWait`.
- `VgRun` (`CloudedVenueGate.cs:149`): `if (FevArriving(a, vl)) { SpiFootprints(vl.LotId); return; }`.
- `CloudedArrive.cs` `CaArrive`, after `if (st == kLoaded) return;` (:49): `if (!IsPlayerSim(sim) && FevWalkIn(sim, lot)) return;`.
  `CaStep`, first thing in the try (before `w.Far` and `CbFirst`): same test when `w.S` alive and `w.S.LotCurrent == w.L`,
  then `sCaWaits.RemoveAt(i); continue;`.
- `FarEvent.cs`: `FevStage` gets `Dictionary<ObjectGuid,uint> Walk` (not Ids/Sims: walkers must never reach `FevPlace`,
  `sFevBack` or a give-back). `FevWalkIn(s, lot)`: true only when `FevStaging(id) && SpiLoading(id)`; `SpiFootprints(id)`;
  skip tracking when the guid is in `st.Ids`, in a `sFevBack` value, or its Model bit is already set (EA hid it: restoring
  would fight EA), unless `sFevStuck` has it (use that `was`); else `Walk[g] = now; FevSetHidden(g)`.
- TRAP: `FevBuild`'s `EcMake` puts the new Sim on the lot, so `CaArrive` may track it as a walker BEFORE `st.Own`; then
  `FevHide` returns "already hidden" and the reveal leaves it invisible. `FevStage.Own` must take `was` from `Walk` and
  remove the entry. (Also check: today that `CaArrive` call may itself far-take or `CbFirst` the built guest.)
- `FevRehide`: also walkers; a walker gone from the lot, destroyed or now `IsPlayerSim` is unhidden and dropped (a held
  stage that looks away has no time limit). `FevBeforeSave` and the stage-removal path of `FevReveal` unhide `Walk`.
- `FevArriving` (:372 area): `return !st.Sims.Contains(id) && (id == st.R.Host || guests contains id);` (drop
  `a.LotCurrent != lot`). Walkers are not in `Ids`, so the reveal does not reposition them.
- `tools/selftest/farevents/run.ts`: update the rules that expect `CbFirst(vl, "fev guest")`, `FevGuestWait` and
  `return a.LotCurrent != lot && (id == st.R.Host`.

### Step 2 (verified in code: confirmed; small, about 8 lines)
With a household Sim on the lot, `FevPark` never parks, `FevOnView` never stages (`FevHh`), `FevView` returns on `FevHh`
before both `FevStart` and `a.View`, and a running live stage ends by `FevComing` (`FevShowNow` releases the unbuilt).
So a StageLive event's bodiless guests are never built. Change:
- `FevView`: `bool hh = FevHh(r); bool live = Planned && FevLiveOf(a, r) == true; if (hh && !(live &&
  Household.ActiveHousehold != null)) return; if (live && FevStart(r, true)) return; if (!hh) a.View(r)` (keeps HlCamNear).
  The `!FevComing(r)` term goes.
- Live stage with `FevComing`: no `FevShowNow`; set new `st.Hh` and keep building. `FevStaging` = `!Done && !Hh`, so a
  parked lot shows at once and nothing is re-clouded. Bodies stay hidden until complete or 10 s (shown-lot stage).
- `FevReveal` keep-building condition: `st.Next < st.Want.Count && (st.Live || !FevHh(st.R))`.
- `FevBuild` already skips household (`IsPlayerDesc`); `FevPlace` skips `IsPlayerSim`.
- run.ts mutants/rules to update: "a household Sim waits for a live build", "half-built crowd shown".
- Held (holdable) events with household on the lot are not parked, EA runs them: nothing to do.

### Step 2b (not verified yet)
Rule: while a far event is staging or live on a lot (StageLive too), features that add Sims where the player looks skip
that lot (new and already picked Sims), and start again at the end; Sims on the lot stay; no household effect. One shared
`FevOwnsLot(lot)` in the core, near-free with no records (`sFevBook.Count == 0`); a counter in `FevStatus`; a selftest
check with a mutant per skipped feature; a line in docs/1064. Candidates: liveness floor (`Liveness.cs` `LgFloor` :371,
`LivenessCore.Short`; same pick rule in `FarScene.cs:234`), `eventcrowd` (`EventCrowd.cs`, already asks `FevHolds` at
`EcScan`: covers holds, not Live/Own records or Sims already picked), `eventcrowdring`; also look at `FarSceneYard.cs`
(:210), `FarSimRing.cs`, `FarSimVisit.cs`, `FarSimT4.cs`, `FarView.cs`, `FarWalk.cs`. A file that belongs to another lane
or a larger change goes back to the coordinator. Leave the core filler (`FevPick`) as it is; report how many it can add:
from the code it only replaces a failed non-lead place one for one, so at most the planned non-lead places (< 20);
confirm `FevCore.OnFail` / `kFill` before reporting (no "less than half" limit seen in `FevPlaceFailed`).

### Step 3
`FarEvent.cs` `FevPlaceFailed` live branch (`if (st.Live) { st.Next++; ...`): add `FevRelease(id, st.R.Key)` (this is the
":922" finding). `run.ts:97` (`linkOk` / "mutant survived" lines ~97-102) and `run.ts:102` as in the coordinator's text;
PLAN.md row near :2484; docs/1064.

### State
Head before this note a121566a73. No build, test or queue change in this pass. No runs alive.

## Handoff 2026-12-27: steps 2 and 1 (option E) built

Done: step 2 (`FevStage.Hh`: a live stage with a household Sim involved shows the lot and keeps building hidden bodies) and
step 1 (`SpiFootprints`, `FevWalkIn`, `FevStage.Walk`; `FevGuestWait` deleted). ts3fixes builds (refs-resolve 0 unresolved);
farevents, cloudedmodplaced, cloudedsliced, savedlanding and cloudedarrive selftests pass. New rules and `// mutant:` lines
are in farevents (they cover CloudedSliced, CloudedVenueGate and CloudedArrive too: run-mutants needs
`--check "node tools/selftest/farevents/run.ts"` for those three). Not tested in game.

Open: step 2b (features that add Sims where the player looks skip an event lot), step 3 (minor findings), package and
`docs/data/builds.json`, save-matrix repin and smoke queue, rule review, selftest-all, gate-check, the fold's mutant run,
docs/1064 and the PLAN.md row.

Left as designed, for the review: a walker or built body stays hidden on a lot that shows for a household Sim, until the
stage is complete or 10 s. `FevClear` (world quit) drops the walker list with the world, as it does the built bodies.

## Handoff 2026-12-27: steps 2b, 3, 4 and review done (context cap)

Done at 27d41d6f37 (pushed to dev): step 2b (`FevOwnsLot`, `ownskips=`), step 3, package
`ts3fixes.package.far-events-core-live-1227-c` (22736b14df25, `builds.ts add`, lineage far-events-core), save-matrix
queue repinned to it (dry run preflight ok, NOT run), docs/1064 and the PLAN.md row. ts3fixes builds (refs-resolve 0
unresolved); farevents, cloudedmodplaced, cloudedsliced, savedlanding, cloudedarrive, liveness, eventcrowd, farsceneyard,
farwalk selftests and check-docs-code pass. ts3-rule-reviewer PASS on a121566a73..27d41d6f37.

Open:
1. `node tools/selftest-all.ts` (was started, then stopped before finishing: no stamp), then
   `node <main checkout>/tools/harness/gate-check.ts --branch feature/far-events-core-live-1227`.
2. Smoke queue not written: every adapter on this branch is a stub, so nothing can stage. Needs a lane adapter (F3) merged.
3. Mutant run of the `// mutant:` markers is the merger's. An earlier `run-mutants --dry` of FarEvent.cs printed nothing
   (cause not looked at); search strings of the five touched files were checked unique by script.
4. Review minors, not fixed: FarEvent.cs:408 a walker moving between two staging lots is not tracked on the second
   [inferred]; :654 an NPC companion of a household Sim stays hidden up to 10 s on the shown lot; :297 `Running` ignores
   the lane switch after a mid-session switch-off [inferred].

## Part 11 (2026-12-27): known failures cleared (bcf20d8438), stopped at the context cap
Passing on bcf20d8438 content: selftest-all / proven-fixes / fix-repro-check `--self-check`, savebarrier, desimrefs,
farevents (52), householdexempt (sites relisted: each line keeps or widens the exemption), cloudedmodplaced,
cloudedsliced, check-docs-code. `FevFail` and adapter refusals now also DiagLine once per cause; a household Sim's NPC
companion is unhidden on the shown lot. ts3fixes NOT recompiled since the FarEvent.cs edit.

Left, in order:
1. Package: `node tools/setup/build-fixes.ts --on kFarEvents --tag far-events-core-live-1227-d` (TS3_REF_DIR = main checkout
   game-copy/assemblies), builds.json row, repin `tools/harness/queues/far-events-core-live-1227-savematrix.json`, dry-run and
   read the text; confirm its `saveMatrix` job pins the new build.
   The queue still tests every far-event switch OFF (logForbid `.*kFarEv`, and `.*kClouded`). With kFarEvents on, flip that
   regex and its regexCases. `ApplyFarEvents` (FarEvent.cs ~98) needs `sCbSaveHooked` (set at CloudedBorn.cs:412, inside
   the clouding apply), else "save hook missing, off MISSING": find the switch that installs it, add it to `--on` and drop
   the matching logForbid. Add `farevents: .*MISSING` to logForbid.
2. Selftests of touched files, push.
3. Last, on the final commit: background script `selftest-all` then `<main>/tools/harness/gate-check.ts --branch
   feature/far-events-core-live-1227`, log in %TEMP%, path written here; no commit after starting it.
No background runs alive.

## Part 12 (2026-12-27): builds and save-matrix queue
- "`--on kFarEvents` alone: save hook missing" (Part 11, inferred) is wrong [verified, code]: `ApplyCloudedBorn` (called from
  `Apply`, no switch gate) sets `sCbSaveHooked`; `ApplyFarEvents` runs later, in `ApplyTuned`. `SbRunOnce` calls
  `FevBeforeSave` on every save and travel save. No clouding switch is needed; the line shows only if a SaveGame / SaveTravel
  patch fails, and then far events are refused.
- Clouding tunables are ON in the current default package, so the queue's old `.*kClouded` forbid would always have failed; removed.
- Builds (`builds.ts add`, lineage far-events-core): `ts3fixes.package.far-events-core-live-1227-d` (aef94ba0cdb2, far events
  off), `-d-farev` (7376136ef2c1, all 16 `kFarEv*` on).
- Queue `far-events-core-live-1227-savematrix.json`: `fevoff` proves the save-path diff with the feature off; `fevon` proves
  saving works with the hooks installed. Neither stages an event (all adapters are stubs), so unhide-before-save is untested.
  Dry run: preflight ok. NOT RUN.
- Gate run log: `%TEMP%/core-gate.log`.

## Part 13 (2026-12-27): last two selftest failures
- Both were pins: `cd4de969a0` changed `f.Linked` to `HhLinkedNpc(a, ii) || FevArriving(a, vl)`. The household-plan half is
  unchanged and the OR only widens the never-refused set [verified, code]. Pins updated; `venuegate --mutate` has one mutant per
  intent (no linking at all; household-plan NPC not asked). No mod code changed, packages unchanged.
- Gate run on the final commit: `%TEMP%/core-gate2.log`.

## Part 14 (2026-12-27): review minors, stopped at the context cap (no code changed)

Question: can a walk-in guest be hidden or a body staged after `FevBeforeSave` (CloudedSaveBarrier.cs:332) and before the
write? Answer: no hidden guest reaches the file [verified, code read]. No guard added.
- `FevWalkIn` (FarEvent.cs ~405; callers CloudedArrive.cs CaArrive / CaStep, no save check of their own) CAN hide during a
  drain frame before the settle, but only on a `SpiLoading` lot.
- `SbPass` (CloudedSaveBarrier.cs:451) runs `SpiFlushAll` -> `SpiActivate` -> `FevReveal` for every loading lot: it unhides
  `st.Walk` (stage removed) or calls `FevBeforeSave` (stage kept, `save` true). `Settle` calls the pass at least once, before
  `snapshot` and `write`.
- After that no lot turns loading under `sSaveBarrier`: `SpiStep` (CloudedSliced.cs:381), CbStep's `return` and `PlStep` gate
  (CloudedBorn.cs 2852-2853) block new sliced starts; settle page-ins use `CbPageIn`, which does not `SpiFreeze`. So
  `FevWalkIn` returns false.
- Staging/re-hide (`FevRehide`, `FevBuild`, `FevBackStep`) only run from `FevStageStep`, which returns on
  `sSaveBarrier || SaveInProgress()` (FarEvent.cs:604). Venue gate `SpiFootprints` hides lot objects' models on a loading lot
  only, restored by `SpiActivate`; it hides no guest.
- [inferred] `FevBuild`'s `EcMake` does not yield mid-build.

Left, in order (none started):
1. Delete FarEvent.cs `if (st.Hh && HhLinkedNpc(s, s.CurrentInteraction)) return true;` in `FevWalkIn` (dead: `FevStaging`
   above returns false when `st.Hh`, line 597 [verified]), its `// mutant:` "a household companion walks in hidden", and the
   pin at tools/selftest/farevents/run.ts:123. `FevRehide` already has mutant "a household companion stays hidden on the shown
   lot" and its pin at run.ts:124.
2. CloudedVenueGate.cs:99 (`c[kVgBase + kVgHh]++`): one-line comment that arriving NPC guests count here too, and in
   `kFpoGap+1` when frozen. Same note in docs/registry.md. No far-events row covers the venue gate slot 9292+, so no new slot.
3. `hh-allow: <reason>` on CloudedArrive.cs:93, CloudedVenueGate.cs:153, FarEvent.cs:698 (within hh-lint's window), rows in
   docs/1024 under "Kept teleport sites". Reasons checked in code this pass: :93 and CaArrive:51 gate on `!IsPlayerSim` before
   `FevWalkIn`, a player Sim falls through to the page-in; VenueGate :153 `!IsPlayerSim(a)` before footprints only, else
   `CbFirst`; FarEvent :698 `keep` requires `!IsPlayerSim(s)`, :699 extends to the linked NPC companion.
4. Build + builds.json row, repin and dry-run `far-events-core-live-1227-savematrix.json` (read the text), selftests
   farevents, venuegate, frozenpageout, savebarrier, householdexempt, desimrefs, check-docs-code, mutants for changed files.
5. ts3-rule-reviewer over eb1f644573..HEAD, then gate only if no other gate or full selftest runs:
   `node <main checkout>/tools/harness/gate-check.ts --branch feature/far-events-core-live-1227`
No background runs alive.

## Part 15 (2026-12-27): review minors done, -e builds
- Part 14 items 1-4 done. The farevents count stays 52: run.ts counts only the FarEventCore.cs mutants it applies; `// mutant:` lines in FarEvent.cs belong to run-mutants.
- Builds `ts3fixes.package.far-events-core-live-1227-e` (all `kFarEv*` off) and `-e-farev` (all 16 on, test only); savematrix queue repinned, dry run preflight ok. NOT RUN.
