# Handoff: special lot kinds (2026-12-05, second agent)

Branch `gaps/lots-special-1205` (worktree `.claude/worktrees/lots-special-1205`, game-copy junction made), base
`gaps/clouded-integ-1205` at 45a1ffb20. Design: docs/370 §59 (holders) and §59.4 (adventure keys); ledger I-660-S01..S06.

Done:
- §59 code (first agent): `CloudedSpecial.cs`, 4 switches, `cloudedcensus` checks, scan flags `--tombs --festivals`.
- §59.4 (this agent): `kCloudedTombKeys` (default off, needs kCloudedTombs). Mark: an adventure-key object no longer holds its tomb
  lot, row bit `CloudedCore.kFlagAdvKeys` (= §55 spare bit 23). Live: due on the first fill pass (`kind=advkey`). Pre-hooks
  `CbAdvKeyHooks` on Opportunity.get_MapTagTarget / Cleanup / CheckRequirement, OpportunityManager.SetupOneListener /
  SetupObjectsPostAcceptance / SetupObjectsPreAcceptance, TombRoomManager.GetTombMarkerLotId. Page-in replay reruns EA's
  `LoadAdventureKeys` for a lot with data keys (world-builder flag, not Isla Paradiso). `Fixes.CloudedAdvKeysDrop(lot)` for re-cloud.
- Treasure-roll pin kept; the mark logs `cloudedborn: tomb treasure roll pin lot=... reason=...` once per lot.
- The 5 switches were missing from build-fixes.ts TUNING_XML (now added); build-fixes.ts got `--name <n>` (a long `--on` list
  exceeded MAX_PATH). Build `build/ts3fixes.clouded-special-1205.package`: kCloudedBorn, Vacant, Venues, Houseboats, WorldTypes,
  DesimStub, Ownables, ReaderProxy, RabbitHoleHold, CatchUp, Tombs, TombKeys, Festivals, DiveSites, Beaches = True (15 read back
  in the package XML). No kCloudedCreateDetect in this base. No native change.

For the re-cloud merge: call `Fixes.CloudedAdvKeysDrop(lot)` in the page-out path before the objects go (next to `CiRelease`,
§58.3). Bit 23 of the row flags is now taken: another branch that claims `kFlagSpare` / `CL_SPARE` conflicts.

Next (in order):
1. Queue `tools/harness/queues/clouded-special-1205.json` (collect-all, `stopQueueOnFail: false`, NOT ARMED), model on
   `clouded-proxy-1205.json` (read-backs, regexCases) and the `clouded-born-ip` / `clouded-epa-mf` repro steps in repros.json:
   (a) IP: dive lot + beach lot born, page-in, round trip, a household Sim scuba-dives / swims there after page-in;
   (b) Egypt via `travel_vacation {world: egypt}`: tomb lots born (`special due ... kind=advkey`, `adventure keys lot=... rebuilt=`),
       explore a tomb, accept an adventure opportunity that asks for a key on a born tomb lot -> `adventure key ask site=` -> the
       opportunity works (map tag / listener set); count `keys-ready=no` lines (I-660-S05: 0 asks before the replay = exact in
       practice); save + reload, state equal; `tomb treasure roll pin` lines name the held lots;
   (c) festival: Seasons new game, B4 placement makes one; `kind=festival` due line, `UpdateSeason` replay without a throw.
   Read-back `ts3fixes: settings on:` for the 5 new switches (regexCases with match/noMatch), `scriptErrorsMax: 0`, household
   untouched check. Dry-run + `chain.ts` preflight; do not arm.
2. Register the build: `node tools/builds.ts add build/ts3fixes.clouded-special-1205.package --name ts3fixes.clouded-special-1205
   --kind ts3fixes --sha256 <sha> --commit <head>`; pair with the integ native.
3. `tools/clouded-holders-matrix.ts`: add the §59.4 flag (adventure key served under kCloudedTombKeys) if the matrix knows
   §59 flags, regenerate CSV/md, report lots gained per world (offline scan cannot see adventure keys: upper bound, I-660-S01).
4. `node tools/selftest-all.ts` 0 FAIL (an `offload3-closure` timeout: rerun it alone).

Open for Rodney: treasure-roll tomb lots stay pinned unless random-equal rolls are accepted (same call as B1). Exact adventure keys
before the replay need the mark's key -> guid list carried to the born game (native row sidecar); build only if the Egypt job shows
asks before the replay.
