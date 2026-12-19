# Clouding gap rerun, three FAILs (2026-12-19, EA 1.69)

Queue `clouding-gap-combined-1219`, branch `test/clouding-combined-1219` @2b1feb34c, package `clouding-combined-1219-ea169`. Logs: that worktree's `probe-out/queue`.

| job | verdict | evidence |
|---|---|---|
| gap2-epvenue | harness bug, test not reached | `step value_mark ...: ERROR unknown command 'value_mark'` at step 4, before Play |
| gap2-destroy-gate | hollow repro | `Teleport Me Here queued`, then `sim_where` gives lot `Low Fat Ranch`, `Take Out Trash`; refusal `a tied Sim uses TrashcanIndoorWithLid: Justine Keaton (retry)` |
| gap2-owned-hold | own check passed; the line is from our venue re-cloud, not from the owned hold | `lot-limit: queued-take-out lot=0x7D6F001A00D62480 ms=60468 limit-ms=60000 end=refused` |

## Causes

- epvenue: `value_mark` / `value_check` were only handled in profile-world.ts. repro.ts sent them to the agent. Fixed in repro.ts; a hollow value_check now prints `FAIL: hollow repro: ...`. `clouded-epvenue-save-pending-sv` (save matrix) uses the same steps and needs this fix too.
- destroy-gate: step 15 waited only for `routing=false`, which the Sim met at home. It now also needs lot `Villa Alto - 2br, 2.5ba`, for up to 60 s, in the three repros that share the step. Whether the Sim arrives in that time is not proven.
- owned-hold: `ownedhold: ... after=object 6C110021167D45C0: owned by a household lot (TrashcanOutside) restored=ok`. Separately, the venue lot (Central Park) was refused with `route cancel in flight 1..15 (retry)`, and once for a tied Sim's route, until the 60 s maximum in CloudedRecloud.cs RcStep. The last try cancelled the routes of two other NPCs (Leighton Sekemoto, Hank Goddard). Inferred: new NPCs keep routing to the park, so each try cancels new routes and refuses. The maximum works as designed; the lot stays loaded.

## Slot fix (7c7d89971): untested

- Counters 6272, 6273 and 9580 were never read. The epvenue run stopped before Play.
- In the same build five other jobs of the queue logged the venue lot's own refusal and none logged `answer lost to`. That is consistent with the fix, not proof: no collision was shown.
- In all five the lot stayed in: WeatherStone on the lot, a household lives here (twice), festival kick pending, route cancel in flight. Some of these jobs do other things to the world. The epvenue job needs `ep-venue recloud lot=... out` and forbids `stays in`, so it can fail on a correct refusal even when the slot fix works. Read 9580 first.

## Open, not built

Design for the venue lot, needs a decision: keep the 60 s maximum per try, and queue the lot again later when the last refusal is `route cancel in flight`, with a maximum number of rounds. No refusal or exemption changes. Do not relax the `lot-limit` guard in queue.ts.

## Rerun

`tools/harness/queues/clouding-gap2-recloud-rerun1-1219.json` (epvenue, destroy-gate), same pins, no new build. Dry run exit 0. Passed: reprostep, fixes-require and repro-loop selftests. Not run: selftest-all, gate, the game. owned-hold is left out: it would hit the same line at random.
