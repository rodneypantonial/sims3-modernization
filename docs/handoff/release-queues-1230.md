# Release queues for the clouding release (branch `feature/release-queues-1230`, 2026-12-30, NOT RUN)

Base: `merge/clouding-final-1229` @ 9d798dd773. No product code, builds or game runs.

## Queues (`tools/harness/queues/`)
| File | Jobs | Est. min |
|---|---|---|
| `release-1-matrix-ea` | BP matrix reload smoke, full trip | 35 |
| `release-2-famswitch-ea` | yes-save, et-yes | 20 |
| `release-3-lotrepair-ea` | lot-repair-older, lot-repair-save-mid, page-copy-save | 45 |
| `release-4-saveown-ea` | safespot-asleep-save, save-own a, b, c | 34 |
| `release-4b-saveown-control-ea` | only if a, b or c is unclear | 12 |
| `release-5-misc-ea` | trip-wait-stuck, marker-last, hhcleanup keep (3) | about 60 |
| `release-resortstaff-ea` | smoke, keep | 22 |

## Pins and repin
Placeholders are the present EA builds: `ts3native.asi.clouding-final-1229-ea169`, `ts3fixes.package.clouding-final-1229b-ea169`, `ts3agent.package.clouding-final-1229b-ea169` (both older than 9d798dd773; resort staff keeps its `-ea169` fixes). The repair, safespot, save-own, marker-last and famswitch queues lost their lane fixes pins: the final build must contain those fixes. `iniBase` values are the source jobs' own. Group 1 had a `ts3native 0.36.379-clrel1228` log requirement; removed.

For the final set, per queue file:
`node tools/harness/repin.ts <final-build-set> --queues "release-*" --include-pinned --dry-run`, then without `--dry-run`.
Not tried: check the dry-run output lists asi, fixes and agent for every job.

## Before running
- Group 1: merge `bugfix/matrix-lot-compare-1230` first (lot compare, page-in handling in `save-matrix.ts`; it conflicts-checks against the cherry-pick of 7208077b61 here, untested).
- Group 1 requires `save-report: ... carried=[1-9]` and `clouded-ids: walk`. A re-clouded lot is a page row; if it never counts in `carried`, the job FAILs (not hollow-PASSes). The regex sample line is made up, not copied from a log.
- Group 1: `--recloud-first` tries household homes before community lots and stops after 5 refusals. Not changed; a former run was refused on a household lot.
- Group 3: the re-cloud slot wait (180 s, hollow before) was NOT lengthened; do that in the repros before running.
- Resort staff: can run now (asi/fixes/agent exist, dry run exit 0) if `CloudedResortStaff.cs` is unchanged in the final build.
- savefail-safespot-release-ea: known issue, deliberately not a release job. No SV/IP matrix queue.

## Missing-grave job: NOT written
Fix: urn save-through, `docs/1061-separate-save.md` section 10 (`.keep-<time>` copy).
Findings (read in source):
- `CloudedBornCheck` ops `urnbreak`/`urnmend` leave one parked NPC urn unattached; need `reflect_set` `Instantiator.kCloudedUrnTestOps` true.
- With release defaults (`kCloudedUrnTripDestroy` on) such an urn is destroyed, with no copy. The keep path for this repro needs that tunable set false in the job (test only, read per call).
- Loading the keep copy needs a new harness step: copy `<save>.sims3.keep-<UTC>` to a new, unused save name. None exists.
Job shape: recloud a lot with an NPC urn; `urnsref`; urnbreak; save under a new name; require `save keep: full copy of the old save made` (first save must already exist, else "no old file"); load the copy; `urns` must say equal; fail if urnbreak says `none parked`.

## Audit
`test-audit.ts --at write`: 0 V, 0 J on all seven; all dry runs exit 0. P lines: repro-sim-wait (save-own make repros), estimate drift (group 5), resort staff foldable.

## Scratch
`C:\ts3wt\release-queues-1230-gen.js` and `-audit-*.log`, `-dry-*.log` (outside the repo).
