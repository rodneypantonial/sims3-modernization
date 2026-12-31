# Release queue audit fixes (2026-12-31)

Branch `bugfix/release-audit-fix-1231` from `merge/clouding-final-1231` @ 92d64d11ec. Not pushed, no game run, no gate.

## Done (33 release queues, 73 jobs; list and hits: `C:\ts3wt\_selftest-logs\release-queue-list-1231.txt`)
- dead-switch 52 to 0: all `offOnPurpose.cloudedrecloudauto` per job (29 forced re-cloud ops, 23 no step needs the trigger). No job switched to `recloudAuto: true`.
- time-limit 37 to 0: `timeoutMin` = all allowed waits + 5 min.
- wait-progress 1 to 0: repro `clouded-lot-repair-save-mid-sv`, content-back wait got `sameMaxS: 230` (maxS 240). The repro is also used by `lot-repair-save-mid-1228-*`.
- Left in audit: 20 `unregistered-pin` (cleared by the final build and repin).
- Checks: JSON parse (1705), fix-repro-check, fixes-require, repro-order-check (2 known hits), repro-wiring self-check: exit 0. test-audit exit 2 (the unregistered pins).

## Doubtful offOnPurpose (no forced op; a reviewer may prefer `recloudAuto: true`)
`save-queue` (clouding-on-proof), `trip-wait-stuck`, `homes-at-load-*`, `j4-smoke`, `bp-reload-world-*`, `proof-errortrap-1231`.
The forced/no-op split was made from job id and recloud op names, not from reading every step.

## Left
- `epvenue-second-newgame` (queue `epvenue-second-newgame-1231-ea`): with `bugfix/recloud-gap-1231` @ 1ca6edb1bf an expansion venue goes out in a new game only when more than 330 m from the household, outside the camera ring, and no NPC on it or heading there. The job accepts for Central Park (0x7D6F001A00D62480) only `out` or a festival refusal and a later step needs `out`, so a correct distance / NPC refusal now fails it. Change: at least one venue must go out and come back complete (hard); a distance or `(stays)` refusal is allowed by name; none out = HOLLOW; later step uses a venue that did go out, or move household and camera far away first. Refusal texts from that branch's source, regexCases good and bad.
- Excluded from the list (not in the run order): `resort-staff-1228-ea`, `safespot-asleep-save-1228-ea`, `release-resortstaff-rerun1-1230-ea`. `release-0-trip-smoke-rerun5/6-1230-ea` not listed (the repin plan names rerun4).
- Matrix jobs: time limit not checkable (save-matrix.ts builds the steps).
