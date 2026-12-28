# Re-clouds after a save cancelled as "walk stale" (bugfix/recloud-walk-stale-1229)

Evidence: the per-lot stamp changes when any household-scope Sim starts or ends a far route (inferred as the usual part; the
stale log names the part since 457324e4f).

## Change
- Switch `cloudedrecloudfarroute` (kCloudedRecloudFarRoute, default ON): a route ending far from the lot stamps as no route
  (`RecloudTriggerCore.StampEnd`). Near and unreadable ends still cancel.
- The commit's `RtNpcHold` re-reads every household-scope Sim: on lot, exit slot, posture, queued target, route end,
  crossing. References of a far route were not re-read there, so `RtRouteTo` now walks them for household-scope Sims (same
  roots and caps as the walk-start route walk; unfinished walk = holds).

## Checks
- Suites recloudtrigger (106 shape checks) and recloud (236/236 mutations) ok. 7 hand mutants of the new rules killed.
- fix-repro-check: 1 FAIL, `clouded-lot-repair-save-mid-sv` regexCases `pagefiles lot-back`: that entry is unchanged by
  this branch.
- No full selftest, gate or game run (release selftest running).

## Open
- Built at 63764bf79, rc 0, in build/ea169 and build/steam167 (ts3fixes.package, off.package, ts3agent.package). Rebuild recipe: (TS3_REF_DIR assemblies / assemblies-ea169, TS3_BUILD_DIR build/<ed>; off arm
  `--on kCloudedRecloudFarRoute=False --name off`). The copies in game-copy predate the `RtRouteTo` change: replace them.
- `builds.ts add` for ts3fixes on/off and ts3agent `recloud-walk-stale-1229[-ea169]` (none registered: queue pin FAIL).
- Queue `recloud-walk-stale-1229-ea` (2 jobs, timeoutMin 60 each): pins moved to asi clouding-final-1229 (0.36.379);
  dry run not repeated since.
- Not proven: gain in game; cost of the added household reference walk.
