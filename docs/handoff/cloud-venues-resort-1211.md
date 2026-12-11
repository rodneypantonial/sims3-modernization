# Handoff: cloud venues + resorts (feature/cloud-venues-resort-1211, 2026-12-11)

Reserved: docs/415 (doc-415), docs/51 §810 (ledger-810). No counter slots needed.

## Findings (static + existing live logs)
1. SV "untagged venue" 28 lots: already covered in game by B3 (kCloudedVenues + CloudedVenueType.cs). Live 12-09 SV logs
   (clouded-proxy-1205-rerun2-1209 sv, careers-park-all-rerun-1209 sv): 26/28 marked; 10 untagged kCommercialUndefined lots
   `venue-type mark ... equal=yes`, page-in `stored=11 counted=11 equal=yes mismatches 0`; 16 tagged (lever 1). Remaining 2:
   0x0908001C9C3DC200 (urnstone + rabbit hole pins), 0x7D6F001A00D62480 Central Park (B4 EP venue target, new game only).
   The matrix "OPEN / 28" is an offline-tool limit (record v32 has no sub type). TODO: clouded-world-scan.ts line ~461:
   with `venues` on, `lt.sub < 0` community lots read lifted ("decided in game: B3 + lever 1"); matrix text in
   clouded-holders-matrix.ts line 24/55 -> "lifted in game, live 12-09 26/28" [verified, counted].
2. IP resorts (3 lots, kEP10_Resort): ResortManager static map [verified, decompiled ResortManager]: HourlyCheck reads objects
   only for active-household-owned resorts or a selectable Sim on the lot; ThoughtBubble/Degradation return on !IsControllable;
   SendNPCsToFeed skips lots without buffets; only DailyUpdate -> DoUpdate harms a born resort (GetMaxOccupancy 0 -> mClosed
   for owner households; UpdateRating on 0 objects). Built (NOT compiled yet): mods/ts3fixes/src/CloudedResort.cs, switch
   kCloudedResorts=true (clouding line ON), Resort fact = no only for a quiet resort (known active household not owning it,
   0 check-ins), DoUpdate hook skips while CbOut(lot) and counts, RsCatchUp in CbVenueReplay runs DoUpdate once at page-in,
   ops CloudedBornCheck("resort"), ("resort-daily"), RsReset at world reset.
3. 21 "unknown venue flag" lots = EP sub types not in PURCHASABLE / NOT_PURCHASABLE (kEP1_HiddenTomb 7, kEP1_BaseCamp 2,
   kEP1_Dojo/ChineseGarden/LandmarkTomb, kHangout, kEP5_CatJungle/DogPark/HorseRanch, kEP7_WerewolfBar 2, kEP9_Arcade/
   UniversityHangout/GroupSciencePark). All already born with all levers (lever 1 venue lift); not item 1 or 2.

## Next steps
- Worktree has no game-copy junction: build needs game-copy/assemblies (link the junction the junction-safe way, or build
  with TS3_REF_DIR=<main>/game-copy/assemblies). Then `node tools/setup/build-fixes.ts --tag cloud-venues-1211`, fix compile.
- Selftest: source-shape checks in tools/selftest/cloudedcensus/run.ts (hook skip needs CbOut + household check; RsCatchUp in
  CbVenueReplay; RsReset in the reset line); selftest-all --changed then full.
- Register ts3fixes.package.cloud-venues-1211 (builds.ts add), reuse asi/ini/agent clouded-cost-1208y.
- Queues (generator like docs/handoff/far-clouding-1208y-1211-gen.cjs at a7e6a557c): clone repros clouded-venue-sv / -ip,
  add `venuetype` (mark no 0, page-in no 0) and IP `resort-daily` + `resort` (mark yes >=1, fail 0) before the save, roundtrip
  after load; logRequire settings on kCloudedResorts; independentJobs true; reach dry-run.
- Chain probe-out/queue/backlog/26-cloud-venues.sh (waits for chain-clouded-1208y END, then no chain/job); PowerShell BelowNormal.
- docs/415 + docs/51 §810 + PLAN.md line.
