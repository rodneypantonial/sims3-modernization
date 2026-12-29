# Handoff: forced repros for the release build (merge/clouding-final-1229)

Nothing was run in the game.

## Built
- `route-save-names` + harness step `save_classes`; draft `tools/harness/queues/drafts/release-forced-repros-1229.json.draft`. Est. 9 min.
  Reach dry-run with older 1228 pins: 0 errors. Limit: `sim_where` routing does not prove a plan hook slept at the save
  (`ours=` in the step's answer counts RouteBackoffHook references; 0 means the save held no hook frame).
- `tools/harness/queues/drafts/save-own-release-1229.json.draft`: save-own-1228-ea with its pins replaced by FILL.
  Its by-hand `save-has-class` checks can now be `save_classes` steps (not done).

Fill: every FILL, then rename to `tools/harness/queues/<name>.json` and dry-run.

## Not built (context cap)
- Same clock (pause, save A, page in, save B, equal `time`): start from agent `time` (`minutes_total`) / `clock_state`.
- Queued save without a ceiling: start from repro `clouded-save-refused-sv`, `CloudedSaveGuard.cs` `SgRetry` / op `saveguard-fail`.
- trip-short-wait-1228 slow arm: not looked at, so no delay op is named yet.
