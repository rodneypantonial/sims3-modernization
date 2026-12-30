# proof-j3-1231: J3, automatic re-cloud after play (one job, not run)

Queue `tools/harness/queues/proof-j3-1231-ea.json`, repro `proof-j3-recloud-sv`, pinned `clfinal1231d-ea169`, about 25 min (estimate, not measured).

| switch | trigger in the job | line required |
|---|---|---|
| kCloudedRecloudAuto | household leaves the Jolina home, camera to the map corner | `recloud-auto: distance camera`, `recloud-auto: lot=0x6C11001CBF267060 out` x2 |
| kCloudedRecloudHomes | the home's only resident is away | same `out` lines, `RcIsOut` true, no forced take-out |
| kCloudedRecloudState | camera page-in, then the resident returns | `recloud in lot=... state=equal` x2; any `differs` fails |
| kCloudedLeftovers | household guitar left on a park, trigger takes the park out | `cloudedleftovers: returned\|done`, guitar family=1 |
| kCloudedRecloudRouteCross | NPC routes during the day (not forced) | `recloud proof: ... kCloudedRecloudRouteCross=N` |

The park is chosen and the guitar placed by test commands (`CloudedOwnedHoldCheck` census and park); the take-out itself is the trigger's.

Open, not provable here:
- kCloudedRecloudNpcCancel: no existing step makes the trigger cancel an unseen NPC's use for sure. Grep the log for `recloud npc-cancel` after the run.
- kCloudedRecloudFarRoute: needs a far route end folded out of a stamp, no step forces it.
- kCloudedOwnedHold: with leftovers on the line is mostly `cloudedleftovers:`; no refusal forced.
- kCloudedTakeoutEndDefer: rare (time-cap flush). kCloudedRecloudKeep: needs its own new-game pinned-lot case.

Unverified:
- Nothing run in game.
- The `recloud proof:` line is not in the pinned build (branch feature/proof-lines-1231): repin before running, or that logRequire FAILS and preflight calls the format unknown.
- Camera distance of 700 m or more is not asserted: the harness cannot compute it. The camera goes to (100,100); `lot_objects` logs the home's `.lot.centre`, check it by hand. A camera that is too near reads HOLLOW (no lot goes out), not PASS.
- RouteCross counting at least once in this job is inferred.
- The park may already be out when the guitar is placed; that step would then fail (harness), not pass.

Next step: repin to a build with the proof lines, `queue.ts <queue> --dry-run`, run.
