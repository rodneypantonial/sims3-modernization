# proof-j3-1231: J3, automatic re-cloud after play (one job, not run)

Queue `tools/harness/queues/proof-j3-1231-ea.json`, repro `proof-j3-recloud-sv`, pinned `clfinal1231d-ea169`, about 25 min (estimate, not measured; job cap 90 min).

| switch | trigger in the job | line required |
|---|---|---|
| kCloudedRecloudAuto | household leaves the Jolina home, camera to the map corner | `recloud-auto: distance camera`, `recloud-auto: lot=0x6C11001CBF267060 out` x2 |
| kCloudedRecloudHomes | the home's only resident is away | same `out` lines, `RcIsOut` true, no forced take-out |
| kCloudedRecloudState | camera page-in, then the resident returns | `recloud in lot=... state=equal` x2; any `differs` fails |
| kCloudedLeftovers | household guitar left on a park, trigger takes the park out | `cloudedleftovers: returned Guitar`, park `out=1`, guitar family=1 |
| kCloudedRecloudRouteCross | NPC routes during the day (not forced) | report only: `recloud proof: ... kCloudedRecloudRouteCross=N` |

The park is chosen and the guitar placed by test commands (`CloudedOwnedHoldCheck` census and park); the take-out itself is the trigger's.

Open, not provable here:
- kCloudedRecloudNpcCancel: no existing step makes the trigger cancel an unseen NPC's use for sure. Grep the log for `recloud npc-cancel` after the run.
- kCloudedRecloudFarRoute: needs a far route end folded out of a stamp, no step forces it.
- kCloudedOwnedHold: with leftovers on the line is mostly `cloudedleftovers:`; no refusal forced.
- kCloudedTakeoutEndDefer: rare (time-cap flush). kCloudedRecloudKeep: needs its own new-game pinned-lot case.

## Audit fixes (2026-12-31, nothing run in game)

- Camera page-in miss is a FAIL. The park must answer `out=1` before the guitar check. Trigger held (`recloud-auto:off`) from the switch read-back until the park is chosen.
- After reload: wait for `CloudedBornLeft` = 0, `reload equal` 1 or more, guitar check last.
- Skip causes: `recloud-auto:sum` is written before each home-out wait (ts3native.log).
- RouteCross, RecloudKeep and OwnedHold are report only (grep the log).

Left open:
- `camera_away` is not on this branch (commit e89814794e, branch bugfix/release-queues-dialog-1231, with tools/harness/camera-pose.ts). So #21/#28 keep the fixed pose and the home-out and home-outs waits keep `hollow`. After that branch is merged: use `camera_away` with lot "7787005354166349920" (no `lot:` prefix), drop the `lot_objects` step, remove those `hollow` keys.
- Park distance is not asserted: no existing command gives a lot\u0027s distance to the household and camera. `OhPark` takes the first park that fits; one too near reads HOLLOW at the `out=1` wait.
- Park steps stay before the save: a park failure still hides the reload part. Moving them after the reload would lose the guitar-after-reload check, and `OhPark` after a reload is unverified.

## Second job (plan only, not built)

- NpcCancel: home loaded, camera away, send Jamie home from the library, then `recloud-auto:now`, require `recloud npc-cancel cancelled`. Verified: the `now` op exists and only asks for one scan on the next step (CloudedRecloudTrigger.cs, RtHarness). Not verified: that the scan picks this home, or that her trip is still cancellable then.
- FarRoute: walk held as in `recloud-walk-stale-forced-fix-sv`, a far route with `go_at`. Not verified: that this folds a route end out of a stamp; the trigger for that was not read in source.

Unverified:
- Nothing run in game.
- The `recloud proof:` line is not in the pinned build (branch feature/proof-lines-1231): repin before running, or that logRequire FAILS and preflight calls the format unknown.
- Camera distance is not asserted: the harness on this branch cannot compute it. The camera goes to (100,100); `lot_objects` logs the home's `.lot.centre`, check it by hand. A camera that is too near reads HOLLOW (no lot goes out), not PASS.

Next step: repin to a build with the proof lines, `queue.ts <queue> --dry-run`, run.
