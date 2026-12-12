# Handoff: clouded-houseboat-live-1211 (docked feed coded, not compiled in game; stopped at the context cap)

Done: in-differ 4 was NOT a false alarm in the read path. A deck's tokens for dock objects read null because the dock's objects are
bound but have not run PostLoad, and Simulator.GetProxy answers null then [verified in ScriptCore]; references inside containers would
have been lost. RcResolve now falls back to GetProxyPreInit, so they resolve; the check is unchanged. Not run live.
Live feed: CloudedHouseboatsLive.cs (HlStep after Cb2Step), NPC-owned docked boats only, pure rules in CloudedHouseboatsCore,
visual required (RcUnitRun, sHlOp), page-in 150 sim-min before the dead NPC move alarm was due. cloudedhouseboats selftest:
34/34 mutants, coverage 48/48 (NOT recorded with gate-check --record-mutation yet).

Left, in order:
1. The build fails on the older door-jig commit: CloudedBorn.cs(1093) CS0019, SlotInfo is a struct compared with null. Remove that
   null test, then `node tools/setup/build-fixes.ts --tag clouded-hblive-1211`, register, `builds.ts check`. More errors may follow.
2. After an early page-in OnStartup rolls a NEW sail alarm (same-day roll gives next day), so a fed boat may sail later than vanilla.
   Consider setting the alarm back to the saved due time (as the depart-soon harness op re-arms it).
3. `gate-check.ts --record-mutation mods/ts3fixes/src/CloudedHouseboatsCore.cs --killed 34`.
4. Queue clouded-hbdock-ip (1208z json) for the live path: edits listed in clouded-doorjig-1211.md item 2. The repro's
   `cloudedborn: status left .. marks [1-9]` steps must be checked too; steps 13 / 18 (recloud-unit-npc) can meet a boat the feed already
   took: accept the automatic `recloud unit out` line. The played family must own no boat. `recloud in` must show no unresolved=.
   Then probe-out/queue/backlog/27-hbdock-live.sh.hold. Dry-run.
5. RecloudKeep: [Clouded] RecloudKeep=1 and KeepObjects=1 are in no shipped ini; the only queues that set RecloudKeep are
   ea-pins-recloud-1211 and ea-pins-recloud-1211-1208z. Code default 0. Needed by: the live re-cloud of keep lots (kept stone, rabbit
   hole, NPC home keep sets: CloudedSecondMark / CloudedRecloudKeep refuse without it) and live sailing. KeepObjects is its
   prerequisite. Should be set in the [Clouded] section of the packaged ts3native.ini (and each clouded queue's ini).
6. NEXT LANE: sailing from a live unit (kept hull and gangway). Design: this file at ee69c3223, "Sailing from a live unit".

## Update (after the cap, step 1-5 done)
- ts3fixes compiles (merged dev 1208z f93838ff3). Build ts3fixes.package.clouded-houseboat-live-1211 registered.
- cloudedhouseboats selftest 40/40 mutants (recorded), coverage 52/52. New pure rules: RearmMinutes (sail alarm), Fallback (GetProxyPreInit).
- Sail alarm: HlNoteDeparture's due minute is kept in memory (sHlDue); once the port lot is back HlRearm puts the alarm back to the
  remaining minutes (HlStep, retried every 5 steps, NPC boats only, never saved). Not run live: log line `live sail alarm kept`.
- Queue clouded-hbdock-live-1211 (repro clouded-hbdock-live, appended to repros.json; the old clouded-hbdock-ip is unchanged). Dry-run clean.
  Assumes the first family owns no boat. Backlog: probe-out/queue/backlog/27-hbdock-live.sh.hold (not in git).
- game-copy/ts3native.ini.clouded-cost-1208z on disk (568ecb889fef) is not the builds.json hash (52f88ee22bfb): the 1208z agent changed it
  after registering; the hold script skips that pin check.
- Left: item 5 (shipped ini sets RecloudKeep/KeepObjects) and item 6 (sailing lane).
