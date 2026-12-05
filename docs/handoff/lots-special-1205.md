# Handoff: special lot kinds (2026-12-05)

Branch `gaps/lots-special-1205` (worktree `.claude/worktrees/lots-special-1205`, game-copy junction made), base
`gaps/clouded-integ-1205` at 45a1ffb20. Design and holder table: docs/370 §59; ledger I-660-S01..S04.

Done: code (`CloudedSpecial.cs`, `CloudedCore` §59 block, one-line hooks in `CloudedBorn.cs` mark + live scan,
`CloudedCensus.cs` hold + cache ctx, `CloudedReplay.cs` replay), 4 switches in `Instantiator.cs`, `cloudedcensus` selftest
(mutations 53/53), scan flags `--tombs --festivals` + self-check. `build-fixes` rc 0. No native change needed.

Next (in order):
1. Build `ts3fixes.clouded-special-1205`: `node tools/setup/build-fixes.ts --tag clouded-special-1205 --on kCloudedBorn,kCloudedVacant,
   kCloudedVenues,kCloudedHouseboats,kCloudedWorldTypes,kCloudedDesimStub,kCloudedOwnables,kCloudedReaderProxy,kCloudedCatchUp,
   kCloudedTombs,kCloudedFestivals,kCloudedDiveSites,kCloudedBeaches` (+ kCloudedRabbitHoleHold / kCloudedCreateDetect if the
   integ build has them); read back the tunings, register in builds.json (`node tools/builds.ts`), pair with the integ native.
2. Queue `tools/harness/queues/clouded-special-1205.json` (collect-all, stopQueueOnFail false), repros from `clouded-born-ip` /
   `clouded-epa-mf` steps: (a) IP: dive lot + beach lot born, page-in, round trip, a household Sim scuba-dives / swims there after
   page-in (logRequire `cloudedborn: special due lot=.* kind=(dive|beach)` only with the switches off; with them on: no due line,
   lot left out until the dive); (b) Egypt via `travel_vacation {world: egypt}`: tomb lots born (`refused ... adventure key` /
   `tomb treasure roll` lines name the held ones), explore a tomb, re-cloud is not on this line: save + reload, state equal;
   (c) festival: no shipped world file has a festival lot, so B4's placement (Seasons new game) makes one; check `kind=festival`
   due line and `UpdateSeason` replay without a throw. Read-back of the four switches in `ts3fixes: settings on:`; scriptErrorsMax 0.
   Dry-run + `chain.ts` preflight; do not arm.
3. `node tools/selftest-all.ts` 0 FAIL (run before step 1's commit); native selftest only if a native change is made.
Open for Rodney: tomb lots with adventure keys stay pinned until an on-demand page-in hook on the opportunity sites exists (needs
`kCloudedStableIds`); treasure-roll tomb lots stay pinned unless random-equal rolls are accepted (same call as B1).
