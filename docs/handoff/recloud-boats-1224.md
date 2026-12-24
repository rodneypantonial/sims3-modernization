# Re-cloud of NPC houseboats and docks (B5), 2026-12-24

Branch `feature/recloud-boats-1224` from `merge/follow-up-fold-1224` @4213112333. NOT RUN in game.

## Built
- In-play trigger: a port lot with a docked hull is pre-checked as a unit (houseboat lot, then port lot) and
  queued as `recloud-unit:<port>`. Switch: the existing `cloudedrecloudunits` (`kCloudedRecloudUnits`, ON).
- Refusals: unit gate (household / selected / unknown scope, moving, departure due, in use), houseboat lot near
  or in view, the lot rules on both members (a Sim on or heading to either; never de-sims). Save running: the job waits.
- An NPC houseboat home does not need `kCloudedRecloudHomes` (household gate and resident exemption stay).
- Half a unit: the trigger pages the houseboat lot back in at once (no retry held across steps); a throw or a
  failed unit word pages back too.

## Static review and pre-mortem
- Save made while out is NOT verified: hull destroyed, houseboat lot unparented natively,
  `Lot.mSavedData.mHouseboatParent` kept (docs/370 sec. 78.2). Sail path keeps the hull live.
- The unit op drops both lots unsliced (one step each): possible hitch.
- Hull and dock of a port: a vacant-port page-out stays the plain op (docs/370 sec. 217.7).
- A lot could be taken by the plain path before its hull is found: the job's `RcUnitRefusal` still refuses it.

## Checks
- `ts3fixes.package` compiles, sha256 a6bf6704dd53da18bf224d53ca7898f19b062417e2cede8041bfef5e3a5e3c2c.
- cloudedhouseboats selftest ok, mutants 54/54. recloudtrigger rules ok.
- recloudtrigger `--mutate`: anchor `route wait: a crossing Sim passes at 2 s` is missing already at the base
  (not from this branch).

## Left
- Register the build in docs/data/builds.json; queue (page out, save, reload, page in; same object counts,
  position, mooring; fail if no unit went out), not armed, dry-run. Base on the save/reload steps of repro
  `clouded-hbsail-live-save` and `recloud-unit` in tools/harness/repros.json.
- docs/index.md line, PLAN.md row, selftest-all, gate-check.
