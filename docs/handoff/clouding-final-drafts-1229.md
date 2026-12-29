# Queue drafts of merge/clouding-final-1229: pins to fill

All files in `tools/harness/queues/drafts`. NOT RUN in game. Fill all once the EA 1.69 package exists.
"fill" = placeholder to replace (`<...>` or `FILL`), per job unless said. "-" = no such field.

| queue (`.json.draft`) | jobs | asi | ini (`iniBase`) | fixes (`fixesPackage`) | agent (`agentPackage`, top) | other |
|---|---|---|---|---|---|---|
| `fade-save-switch-forced-1229-ea` | 1: sv-fade-save-switch | fill | fill | fill | fill | `gateBranch` |
| `recloud-walk-stale-forced-1229-ea` | 2: sv-walkstale-control, sv-walkstale-fix | fill | fill | fill | fill | `gateBranch` |
| `save-ceiling-forced-1229-ea` | 1: sv-save-ceiling | fill | fill | fill | fill | `gateBranch` |
| `save-same-clock-forced-1229-ea` | 1: sv-save-same-clock | fill | fill | fill | fill | `gateBranch` |
| `release-forced-repros-1229` | 1: route-save-names | fill | fill | fill | fill | `pinReason`; `gateBranch` already set |
| `save-own-release-1229` | 7: save-own-a, b, c, d, e, control, matrix | fill | fill (a, b, d, control, matrix); c, e: - | fill (same five); c, e: - | fill | `pinReason` (all 7); `ourMods` in c, e (the text says it was `false`); `gateBranch` already set |

Before the dry run:
- The first four need `agentPackage` and `fixesPackage` built from this branch (walk-* and fading ops, per their notes).
- Then rename to `../<name>.json` and run `node tools/harness/queue.ts <file> --dry-run`.

2026-12-30: `bugfix/hhnull-early-1230` @ b6f273189c is merged. The `agentPackage` and `fixesPackage` pins are still unfilled: build them from the head after the last lane.

Open self-check failures after the merge (fix before the gate):
- `waitinglocals`: `Ts3Fixes.Fixes+BHhCleanupHook::CleanupHook()` has a local `HdTown` (from `bugfix/hhnull-early-1230`): fix, or a line with a proof in `waiting-hooks.txt`.
- `oldframes`: unused allow lines `CbTask.Simulate@v0.3.5`, `@v0.3.6`, `@v0.3.7` (release side).
- `hookbodies`: `CbVenueTypeHook.UpdateHook` differs from v0.3.5, released body not kept (release side).
