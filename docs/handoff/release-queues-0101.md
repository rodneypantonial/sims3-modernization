# Release queues for the final build set clfinal (2027-01-01)

Branch `bugfix/release-queues-0101` from e67984b0f1. File work only: nothing built, pinned, armed or run in game.
The old worktree's branch (47fe2188e4) is an ancestor of this one, so no queue had to be copied. The job minutes of the old plan are in
`release-queue-state-1231.md` (per job, with their source). This file replaces its chain list.

Every EA queue below needs the same pins: asi, ini, fixes and agent of `clfinal-ea169`. Exceptions are in the pin column.
`node tools/harness/final-repin-1231.js . clfinal-ea169` writes them once the builds.json rows exist. A dry run with that tag gives 0 errors.
It writes gateBranch `fold/clouding-final-1231`: change `GATE` in the tool if the gate runs on another branch.

Minutes: m = taken from the old plan (measured median, note estimate or history), e = queue note estimate, L = time limit (no estimate exists, the real time is shorter).

## Chains, EA 1.69, this laptop: 106 jobs, 2399 min

The first column is the plan's grouping. The files that run are `tools/harness/chains/release-0101-NN.sh`; their table is in `release-chains-0101.md`.

| chain | queue | jobs | min | proves | pin |
|---|---|---|---|---|---|
| 1 (233 min, 18 jobs) | cloud-step-stall-smoke-1231-ea | cloud-step-stall-1231, cloud-step-quiet-1231 | 15 e | the 200 ms step meter catches a stall and is quiet without one | final |
| 1 | pair-mismatch-1230-ea | smoke-pair-mismatch | 8 m | a mixed build pair is refused | keeps old asi and ini |
| 1 | release-1-matrix-ea | release-matrix-bp-smoke-ea | 25 m | save and reload, lots compared | final |
| 1 | release-5-misc-ea | trip-wait-stuck | 4 m | lots do not come back half loaded (20 lots out) | final |
| 1 | reload-world-1229-ea | 3 jobs | 53 m | world reload, in-world load, compaction | final |
| 1 | spawnclear-proof-merged1-1230-ea | smoke-refuse-first-spawnclear | 28 m | object loss fix, by object id | final |
| 1 | release-1-matrix-ea | release-matrix-bp-trip-ea, release-matrix-damaged-ea | 54 m | trip with the shipped trigger on; damaged page | final |
| 1 | release-3-lotrepair-ea | 3 jobs | 12 m | lot repair, page copy | final |
| 1 | release-4-saveown-ea | safespot-asleep-save-ea, save-own-a, -b, -c | 34 m | SafeSpot save during a held route check; own saves | final |
| 2 (214 min, 22 jobs) | release-1-matrix-ea | release-matrix-pageinfirst-ea | 12 m | page in before the first save | final |
| 2 | release-2-famswitch-ea | 2 jobs | 8 m | family switch, Edit Town | final |
| 2 | release-5-misc-ea | recloud-marker-last-sv, 2 hhcleanup jobs | 28 m | marker destroy time; household cleanup | final |
| 2 | release-4b-saveown-control-ea | save-own-control | 12 m | control; only if save-own a, b or c is unclear | keeps old pins, needs `gateWaived` |
| 2 | clouding-on-proof, grave-save, lot-page-copy, lot-repair-page (EA) | 1, 1, 2, 2 | 40 m | save queue, graves, page copy, repair | final |
| 2 | recloud-walk-stale-forced, epvenue-second-newgame, errortrap, firedamp, fireparty, npccancel, shopstock | 2, 1, 1, 1, 2, 1, 1 | 114 m | one shipped feature each | final |
| 3 (216 min, 4 jobs) | clouded-frozen-requeue-contract-r7-0101 | clouded-frozen-requeue-bp-rerun5-0101 | 15 e | a frozen take-out is asked again and clouds | final |
| 3 | clouding-savematrix-frozen-requeue-quiet-town-1231 | smoke, bp | 10 e, 93 e | every save path is loaded back (`--path-loads`, only here) | final |
| 3 | npc-trip-0101-ea (draft) | npctrip-visit | 98 L | cancelled visit is given back | FILL |
| 4 (218 min, 2 jobs) | npc-trip-0101-ea (draft) | npctrip-guest, npctrip-save | 100 L, 118 L | party guest with switch-off control; trip over save and load | FILL |
| 5 (202 min, 2 jobs) | npc-visitor-service-0101-ea (draft) | npctrip-osvisitor, npctrip-service-1 | 86 L, 116 L | burglar, repo man, service workers | FILL |
| 6 (237 min, 15 jobs) | old chain 3: proof-j3, j4, j5, j6, homewake-force, j2 (j2-all) | 15 | 237 m | features that ship on | final |
| 7 (239 min, 12 jobs) | old chain 4: proof-j2 rest, farwake, route-sample, resortstaff, homes-at-load (3) | 12 | 239 m | same, then switches off as shipped | final |
| 8 (235 min, 7 jobs) | old chain 5: homes-at-load-su, homewake-matrix, rabbithole-cloud | 7 | 235 m | switches off as shipped | final; homewake-matrix fixes = clfinal-homewake-ea169 |
| 9 (186 min, 9 jobs) | old chain 6: rabbithole-resort, proof-three, slcancel-leftover, resort-guests | 9 | 186 m | late proofs | final |
| 10 (172 min, 9 jobs) | old chain 7: visit-home-rerun1, clouding-off-l1-rerun1, alarmcarry | 6 | 118 m | late proofs | final |
| 10 | recloud-gap-detach-1231-ea | 3 jobs | 54 e | gap detach, ships off | final |
| 11 (50 min, 2 jobs) | proof-routetied-cancel-0101-ea | sv-proof-routecancel, sv-proof-tiedcancel | 50 e (limit 110 each) | route and tied cancel; both switches ship off, the repros set them to true and read them | final |
| release-0101-15 (108 min limit, 1 job, last) | clouding-recskip-gates-rerun1-1224 | recskip-gates-1224 | limit 108 | records skipped on a new game, and the page-in gates of the player paths; RecordSkip ships on in the managed code (kCloudedRecordSkip); the job sets it and the ini key and reads it back | OPEN |
| release-0101-16 (about 65 min estimate, 2 jobs) | clouding-several-switch-0101-ea, clouding-edit-town-0101-ea | clouding-several-switch, clouding-edit-town | 40 e, 25 e (limit 175, 150) | several lots back at once and a family switch; edits in Edit Town with lots clouded before the entry | OPEN |

release-0101-15: pins and the version line `^ts3native OPEN ` are OPEN; final-repin-1231.js pins the queue with the rest.
Open work (recskip, Steam travel, FloorOwnerScrub queues): `release-gaps-0101.md`.

## Steam 1.67, Alienware: 13 jobs in existing queues, all need the final Steam set (asi, ini, fixes, agent)

Limits, not estimates: jig-born1-save-1231 (2 jobs, 50), jig-reload-ab-1231 (5, 110), retry-refs-1231-steam167 (1, 45), lot-page-copy-1228-steam167
(2, 235), lot-repair-page-1228-steam167 (2, 352), lot-repair-save-mid-1228-steam167 (1, 162). Together 954 min of limits.
Plus one run without a queue on this branch and the Build mode queues:
- Travel and save + quit: clouding-savematrix-recloud-frozen-1229-rerun6-20261231 (see point 2).
- FloorOwnerScrub: queues floor-owner-scrub-0101 (3 jobs) and floor-owner-scrub-control-0101 (2 jobs), 112 min estimated, see `release-gaps-0101.md`. The ini must have no active FloorOwnerScrub line (the shipped one is a comment). ts3native.log must show
  `OK   ea fix floor owner scrub (FloorOwnerScrub=1)`. Also read the counter line: stale draws skipped above 0, freed-owner hits 0, scrub time
  total and maximum; 30 of 30 rounds, 0 new script errors. Stale draws 0 means the fix was not exercised.

## Open points

1. Fixed. The audit demands a decision because the harness turns the re-cloud trigger off in every job without `recloudAuto`, although it ships on.
   Both queues now give a reason in `offOnPurpose`: they force one lot out and compare objects, and a trigger take-out would add lots.
   The shipped trigger is proven in the matrix by release-matrix-bp-trip-ea. clouding-savematrix-recloud-frozen-1229 is marked DO NOT RUN (same jobs, older builds).
2. Done: rerun6 is on this branch with `--recloud-auto` in save-matrix.ts (see `release-gaps-0101.md` section 1). Steam only, its pins are old.
3. Limit raised from 120 to 180 min. Estimate [inferred]: 45 min plus 6 loads of at most 8 min = 93. The 8 min is an upper bound taken from
   release-matrix-bp-smoke-ea (25 min for start, save and its reloads). No load times were found in the matrix result files.
4. Both drafts and their 5 repros are merged. kCloudedRecloudTripResume is true in code (Instantiator.cs:1508). npctrip-visit, -guest and -save cover it;
   guest has the switch-off control. They stay `.json.draft` until the FILL pins are filled. The repin tool does not read drafts.
   Their log texts must be checked against the joined code first.
5. They agree. The code default is false, the ini has no key for it (managed switch), and only recloud-gap-detach-1231-ea names it.
6. Both jig queues have REPIN BEFORE THE RUN in their note.
7. safespot-asleep-save-1228-ea is marked DO NOT RUN. Its job is in chain 1 through release-4-saveown-ea, which the repin tool covers.
8. See the Steam section.
9. trip-wait-stuck is in chain 1. Its 4 min comes from unrelated jobs, expect more.
10. Exists. queue.ts FAILs any job with a `clouding-step:` line over 200 ms in play; steps over 50 ms are listed. CloudedStep.cs is on this branch.
    cloud-step-stall-smoke-1231-ea proves the meter and now runs first. No new job needed.

## Audit (`test-audit.ts --at write`, the 39 EA plan queues plus the quiet-town, recloud-frozen, r7 and step-stall queues)

- V: unregistered-pin 22 (farwake 4, homes-at-load 4, homewake-force 4, homewake-matrix 4, rabbithole-cloud 3, shopstock 1, resort-guests 1, visit-home 1).
  The repin removes them. All other EA plan queues: 0.
- V fixed: dead-switch in the two frozen matrices and the three Steam lot queues (reason copied from the EA twins); wait-progress and log-match-none
  in repro clouded-frozen-requeue-bp (stall limit 270 s; a report-only step that could not fail is gone, its line stays in ts3native.log).
- V left: dead-switch in jig-reload-ab-1231 (5) and retry-refs-1231-steam167 (1): the Alienware must say on or off.
- J, not judged: require-stricter release-1-matrix-ea 1, release-5-misc-ea 1, clouding-off-l1-rerun1 1, recloud-gap-detach 1; older-lines release-5-misc-ea 1;
  pending-once reload-world-1229-ea 1; pending-trigger frozen-requeue-contract-r7 1; recloud-unread recloud-gap-detach 2; one chain budget line.

## Not done

- The two npc drafts were not audited again here. No selftest suite, no gate.
- queue.ts --dry-run was tried only on the quiet-town queue: refused, its old packages are no longer in game-copy. Repeat on all queues after the repin.
- The chain minutes of old chains 1 to 7 were taken over, not checked again.
