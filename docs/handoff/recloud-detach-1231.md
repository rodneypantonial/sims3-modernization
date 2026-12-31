# Re-cloud: detach in its own step (recloud-commit-stall-1228 step 3)

Branch feature/recloud-detach-1231 from merge/clouding-join-1231 @ 9fb9bab60b. Not run in game, not pushed, no gate.

## Switch
`cloudedrecloudgapdetach` (`kCloudedRecloudGapDetach`), default off. On, and only for a sliced drop: the commit step ends after the
page row and the slice record; `RcSliceDetach` runs as the first drop step. Off: it runs in the commit as before.

## Gap rules
- Save, travel, arrival, lot entry, page-in: all go through `RcSliceFlush` -> `RcSliceTick`, which runs the pending detach first.
- World quit: unchanged docs/370 section 205 behaviour (the drop is cancelled, detach included). Save-and-quit saves first, so it
  flushes. Nothing of a quit world is kept.
- After the gap the lot's native object ids (as a set) and the kept items (destroyed, unslotted, inventory layout) are compared
  with the commit's. A difference throws before anything is detached or destroyed: `RcDropThrew` books the lot out with every
  standing object left in place, and the page-in brings only what is missing. So an added object stays, a destroyed one comes back
  from the row, a moved kept item is not emptied out of its container. It also sets `sRcDamaged` and the job answers FAIL, as any
  thrown drop does.
- [inferred] that the native page-in skips ids already standing (the existing `RcDropThrew` contract). No test covers a real difference.

## Tests
- tools/selftest/recloud: `GapDiff` cases and 3 mutations; source checks for the save, arrival, flush and detach-first wiring
  (text checks, not a run of the flush).
- tools/selftest/recloud/run.ts rc=0, 262 of 262 mutations caught. tools/setup/build-fixes.ts compiles.
- Queue dry-run: parses; 4 pin FAILs only (the `<build>` placeholders).

## Game run (not started)
Queue tools/harness/queues/recloud-gap-detach-1231-ea.json (about 15 min), repro recloud-gap-detach-sv. Replace `<build>` in the
four pins with the final build. Harness op `recloud-gaphold` holds the detach step so the save lands in the gap.
Not covered in game: arrival, travel and quit in the gap, an object added or destroyed in the gap.

## Left
Run the queue; before release decide whether a difference should set `sRcDamaged`; the sim-step detach time (27-71 ms) is logged
only as `recloud-detach: us=` when the switch is on.

# Review fixes, 2026-12-31: WIP, stopped at the context cap

Done (fix 1): `RcSliceTimers` = `AcCapture` + `FpoGlobalRehold`. With a gap it runs in the commit step, else in `RcSliceDetach`; never
both. The gap is now taken only for a frozen lot (`FpoFrozen(id)`); any other lot detaches in the commit, because its own timers would run.
`tools/setup/build-fixes.ts` rc=0 (its portalplan-test step was skipped: no unpacked MonoPatcher package on this machine).

Red or not run:
- `tools/selftest/cloudedalarmcarry/run.ts`: 3 FAIL. Two seen: "RcOut must wait for a running yielding alarm before anything is written",
  "placeholder: noted at the page-out, repaired after AcApply". Not checked whether they were red at 1a09ec78f3. The source checks look for
  `AcCapture(lot, id, rkDrop);` in the commit; that call now sits in `RcSliceTimers`.
- `frozenpageout` (lines 123, 124, 144, 464, 473, 474) and `keepkinds` (line 127) check the same text: not run to an end, expect the same work.
- `recloud`: its one wiring regex was adapted; the suite was not run on this head. No new test or mutant.

Not started: fixes 2, 3, 4 (PLAN.md row), 5, 6. Until fix 2 is in, a gap difference still sets `sRcDamaged` and books the lot out with
standing objects. Do not turn the switch on.

## Fix 2: cancelling looks possible (code read, not built, not run)
- Native: `CloudedIc.Done(lo, hi, 0, 1)` ends a row without loading anything (`ClDoneImpl`, `ClRowEnds(0, n)` true); `CloudedSaveLoad.cs`
  (kept as loaded) already uses it on a lot that stands. It also clears the keep ids. It deletes no page file: `ClPrunePages` removes pages
  without a row at the save, as after any page-in. Side effects: `ClBadProve(id)` and the `pagedIn` counter count it as a good load.
  Check `CbIndex(id) < 0` afterwards; if the row stays, the lot must be booked out (separate exception, no `sRcDamaged`).
- `sRcLots` has no entry yet in the gap (`RcSliceEnd` / `RcDropThrew` add it), so `RcIsOut` is false after the row is gone.
- Order: count `sCiDangling + sCiUrnDangling`; `CiUrnsBack(id, true)` (reserve ids, staff list, urns), `CiReattach(id)`; `Done`;
  `sSgDue.Remove`, `sCbEnsureBase.Remove`, `sAcCarry.Remove`, `sAcLeft.Remove`, `RcDropTokensIdle()`; `FpoRelease(id)` (cancel form, gives
  the timers their time back); answer `recloud: refused ... changed before detach (retry)`; `sRcJob` cleared as in the other ends.
  `sFpRc` keeps the old fingerprint until the next take-out replaces it.
- `Reattach` leaves a ref in `sCiOut` when its object is gone, and counts dangling only when the object is there and the attach fails. So
  what is left over = destroyed by the game in the gap; a rise in dangling = a real failure. A destroyed urn stays in `sCiUrns`: decide
  what the held description does then (save guard line 1263 and 1362 read it).
- `RcHullsOut` clears a hull's lot id before the gap. Simplest: no gap when the drop has a `Houseboat`, and none for a unit's lots.
- Still to read: `RecloudTriggerCore` line 325 (how the answer is parsed, cooldown for "(retry)"), and the save barrier: `CbPageIn` answers
  false right after a flush (`PageInAfterFlush`), so check that a save goes on when the flush cancelled the re-cloud and the lot is in.
- `RcSliceTick` calls the detach too: a flush must stop there after a cancel, before the destroys.

## Fix 3, first candidates (inferred)
Global timers created after the freeze census are not in `sFpoHeld`; owner-less timers; scripts already running on an object; a Sim that
acts on the lot. State or timers changed after the page and `AcCapture` are lost at the detach when the ids stay the same.

## For feature/pagewriter-1231 and feature/recloud-stampwalk-1231
On merging this head take over: `RcSliceTimers` (no second `AcCapture` / `FpoGlobalRehold` in `RcSliceDetach`), the `FpoFrozen(id)` condition
on the gap, and the `recloud` wiring regex. More follows with fix 2.

# Fix 1 and fix 2 done (after the WIP section above; not run in game)

Fix 1: `cloudedalarmcarry`, `keepkinds`, `frozenpageout` green. All their FAILs came with the detach move (293ac1f2fb), not from the
base: they matched the text of the old inline calls. Adapted, same behaviour required (capture before the destroys, rehold right after
the capture and before `MrpMark`, no yield between the census guard and the drop). `recloud`: flush and compare wiring regexes adapted. Last full run on this code: 262/262 mutants, 52/52 call sites, one stale anchor
(takeout-endframe flush) fixed after it; the sections from there to the end were then run alone, rc=0. The `stepped` guard check passed.

Fix 2: a gap difference now calls `RcGapCancel`: urns and ids back, `CloudedIc.Done(..,0,1)`, held state dropped, timers released, answer
"recloud refused ... (retry)". No detach, destroy or `sRcDamaged`. `RcSliceFlush` then returns false and leaves no flush stamp, so a save or
page-in goes on at once. Row still there: booked out (`RcDropThrew`), answer FAIL, no `sRcDamaged`. Dangling rise: answer FAIL.
No gap for a unit op or a drop with a houseboat. Behaviour test `tools/selftest/recloud/gap.ts` (real methods, stubbed game, 10 mutants).
EA 1.69 compile: `TS3_REF_DIR=<worktree>/game-copy/assemblies-ea169`; the default ref dir is not that one.

Open:
- An urn the game destroys in the gap stays held; the save guard names it ("urn did not come back"). Nothing is deleted. No rebirth path was checked.
- A kept item moved in the gap stays where it is. Career refs to an object destroyed in the gap stay in `sCiOut`.
- `Done` also counts the cancel as a page-in (`pagedIn`, `ClBadProve`).
- Fixes 3 to 6 not started. The switch stays off.

For feature/pagewriter-1231 and feature/recloud-stampwalk-1231: take `RcSliceDetach` as `bool`, `RcGapCancel`, `RcSliceGapStep`,
`RcSliceAnswer`, `RcIsHull`, `RcSlice.GapEnd/GapIn`, `recloud/gap.ts` + `GapStub.cs` (new stubs needed for any new call in
`RcSliceTick`, `RcSliceFlush` or `RcSliceDetach`) and the adapted checks.

# Urn in the gap, fix 3 and fix 4 done; fixes 5 and 6 open (not run in game)

Urn: no other fix covered it. `CiUrnsGone(lot, was)` runs in `RcGapCancel` when the row is gone. An urn that was live at the commit and is gone
now ends its hold; its Sim gets the call EA's `Urnstone.Dispose` makes (`SimDescription.Dispose(true, false, false)`, read in the 1.69 IL),
or no dispose when the Sim is out or another urn has it. Stays held (save guard names it): a born urn (`sBuParked`), a household, selected,
related or unknown-scope Sim, an urn already missing at the commit, any urn while the row stays, Edit Town, travel.

Fix 3 (a change under the same id):
- Closed: an object the game destroyed whose id is still in the native list (`RcGapIds`, same filter at the commit and after the gap).
- Known limits [inferred, from reading code], lost at the detach because the page has the older state: position, slot or parent of an object that is not
  "kept"; script fields and inventory of a lot object; a timer added after `AcCapture`; writes by owner-less Global timers and by scripts already
  running. Cause: nothing compares contents. The docs/402 guard (G1/G2) sees placement and destroy on a frozen lot; whether it covers this gap
  was not checked. `RcPose` at both ends would show a moved object; its cost per lot was not measured.

Fix 4: PLAN.md row in "Clouding switched off, to fix".

Fix 5, open (text of the review): behaviour tests with mutants for a timer due in the gap; an object added, destroyed, sold and moved off the lot
in the gap; ids reattached after the cancel; the trigger still running afterwards. `gap.ts` has: added, destroyed (id gone and id lingering), the
reattach call, no `sRcDamaged`. Missing: the timer, a sold or moved object that is alive elsewhere, a real `CiReattach`, the trigger's next try.

Fix 6, open: one more job in recloud-gap-detach-1231-ea.json: a non-household lot object is destroyed in the gap (under `recloud-gaphold`, small
harness op), then save, then the count and id comparison. Dry-run and test-audit.ts, do not start it.

For feature/pagewriter-1231 and feature/recloud-stampwalk-1231, also: `RcGapIds`, `RcGapCancel(s, diff, was)`, `CiUrnsGone`,
`CloudedIdentityCore.UrnGoneFree`, and `CloudedIdentityCore.cs` in the gap test compile.
