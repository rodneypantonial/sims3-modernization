# Handoff: clouded-houseboat-live-1211 (design only, NO code yet; stopped at the context cap)

Branch off 228c3a047; worktree has the game-copy junction and build/. Read this file, then edit. Paths: `mods/ts3fixes/src/`.
Already ON in Instantiator: kCloudedHouseboats, kCloudedHbSail, kCloudedRecloudUnits, kCloudedRecloudKeep, kCloudedSecondMark.

## in-differ 4 (task 3): cause found
The 4 page-ins are 2 lots x 2 cycles. All say census=equal pose=equal state=equal, with no nulled / changed / dangling / FAIL catch-up.
The only thing making `inOk` false (CloudedRecloud.cs:1748) is `unresolved=26` [verified, 1208y hbdock log 5526-5557, 5681-5718].
The 8 ids the log names are objects of the unit's own port lot (parking space, stairs, lights). `RcSeed` writes a token for EVERY live
outside object, referenced or not; the deck page is written while the dock is live, so it holds tokens for the dock's 13 objects.
Read twice = 26 [inferred]. The counters are shared, so the port's line repeats them. Not the door-jig bug.
No direct field that was set reads null after the page-in (RcNulled; references inside containers are not covered), so this looks like
a false alarm in the verdict, not a changed boat.
Fix: in RcUnitRun collect the port lot's object ids before its RcOut into a session map (clear in RcUnitWorldQuit). RcMarshaler.Read:
object token with an id in the map counts in its own counter, not sUnresolved (reset at :1667); print ` unit-partner=N` on `recloud in`.
Unit only: do not relax other lots.

## Live feed (task 1)
- New CloudedHouseboatsLive.cs, `HlStep()` right after `Cb2Step()` (CloudedBorn.cs:2092). Copy Cb2FeedStep (CloudedSecondMark.cs):
  `RcHarness("recloud-unit:0x<PORT lot>")`, wait while sRcJob != null, log the answer. Pure rule in CloudedHouseboatsCore (tested).
- Due as Cb2Step: household known with LotHome, live, not CAS / buy / build / edit town / PlayFlow / travelling, no save, not paused,
  2 s settle, second pass and its feed done, RcUnitsOn().
- One list per load: NPC boats first, then vacant. RcUnitGate already covers household sails / boat / port household / departing soon /
  docked only. Lots it refuses may be rechecked about every 120 sim-min (cheap). A lot that ran the op is never retried that load
  (a refused RcOut walks the household, about 600 ms); a boat paged back in is not fed again.
- Check that CbStep's task stays alive with no born lot (CbEnsureTask).
- Seen rule: RecloudDecide does NOT test CameraNear, but the live scan's Decide / HpMust page a near lot in. So the feed must refuse when
  CldNear(CameraController.GetTarget(), dock or deck lot), else it thrashes. It must also require the visual: Mark op 11 rc > 0 before
  RcOut (today only logged). ini HouseboatVisual=1 is set in ts3native.ini.

## Sailing from a live unit (task 2): what assumes the load-time mark
1. HsMarkUnit / HsKeepDock (keep hull and gangway) run only at the mark; a live unit out destroys both, so no boat can sail.
   Fix: in RcUnitRun, if HsOn() && hb.Household != null && RkNativeOn(): sHsKeepPort[portId] = {hull, gangway}, skip visual op 11.
   RkNativeOn needs ini [Clouded] RecloudKeep=1 and KeepObjects=1. My grep found no RecloudKeep line in any ini: CHECK (code default 0).
   Not live = whole unit, as today.
2. RcOutIter (CloudedRecloud.cs:1221): else-if sHsKeepPort: rkKept = vector ids whose parent chain (Slots.GetParentId) reaches the hull
   or gangway, rkKinds="sail"; refuse if a kept object holds inventory. RkRegister / RecloudOutSame / RkLive already handle rkKept.
3. CloudedRecloud.cs:1332 `RcHullsOut(vector)` must be `RcHullsOut(rkDrop)`, else the live kept hull is cut from its deck.
4. After the boat sails, the port's page-in fails: native answers -7 when `before < kept`, or when a visiting hull adds objects
   [verified in code, ClPageInPrep clouded.cpp:1767]. Before the native page-in (next to RcBeforePageIn, CloudedBorn.cs:1494 and
   CloudedSliced.cs:363) set the kept count again: RcKeep op 4, n = lot objects that are kept ids or under a live hull / gangway.
   Read ClIcRcKeep (clouded.cpp:2444) first: whether op 4 replaces an existing row or only appends was not read.
5. RcFinish for a sail port: strip kept and hull-under ids from r.Census, nowRaw, r.Refs (keys "ID16:") and the grown check. Pose lines
   carry class, not id: filter in RcPose. Else every trip reads differs / "FAIL page-in created objects".
6. HsWorldLoaded's H0 probe runs at load only: also call Mark(14, deck, hull) and log the H0 line after a live unit out.
7. Read, no change seen as needed: HsDeckBorn, HsStandIn, Dispose hook, HbUnitBorn, hand-off interaction, RcHullRebind / RcHullRepair,
   save snap, HbLive.
Not verified: the deck imposter riding a live hull (I-811-3), script twins of kept objects (docs/51 821-822). No live run.

## Queues and the rest (task 4), not started
docs/handoff/clouded-doorjig-1211.md items 1-3 still apply (compile, mutants, register, queue edits). Difference: with the feed, hbdock
expects automatic `ts3fixes: recloud unit out unit=N ... household=npc|none` lines, sail H0 waits for one, in-differ should read 0.
Then both replacement scripts as .hold; selftests cloudedhouseboats, hbsail, recloud, cloudedborn.
