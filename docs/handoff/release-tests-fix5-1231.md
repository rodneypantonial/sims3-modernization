# release-tests-fix5-1231

Audit fixes to six test queues. Test files only, no game run.

## Done
- clouding-off-l2-1231-ea: timeoutMin 95 both jobs. l2-npc-save-off judged from its 45 steps: the three kCloudedGeneric* switches are off as shipped and read back; recloud-out, placed objects and the catch-up line are preconditions with hollow texts. No job proves the household replay exemption (CloudedCatchUp CxRun household exit): household lots never cloud.
- slcancel-leftover-1230-ea: dialog_expect repeated before original steps 10, 25 (drain) and 11, 23, 33 (mid); timeoutMin 105 / 125.

- recloud-commit-stamp-1230-ea: timeoutMin 55/90/90/90, new-1/new-2 require a `result=decided` line; the dec package carries kCloudedRecloudStampDecide.
- recloud-commit-sizes-rerun2-1230-ea: timeoutMin 55/90/90; both recloud queues note the repin and run order (last, alone, sizes then stamp).
- trip-hold-port-1228, save-trip-hold-1222: travel-hold / save-guard / bornurn keys start `^ts3fixes: `; repro save-trip-hold-sv holds lots clouded into the trip, dialogs re-armed (900 s), timeoutMin 140.
- trip-short-wait-1228: trip-wait-stuck job removed (release-5-misc-ea on fix2 has it, same repro and checks); trip-wait-slow requires a hold end `go`.

## Left
- test-audit V dialog-window on trip-wait-slow-1228 (dialog_expect 1800, cap 900), and no re-arm before its later loads (steps 12, 21, 26): the repro belongs to the fix2 agent.
- release-5-misc-ea on this branch still has unprefixed keys: merge fix2 too, or trip-wait-stuck runs in no working queue.
- test-audit V fix-missing on save-trip-hold-1222 (NOT ARMED, old pins): repin.

Checks: JSON, fix-repro-check, fixes-require, repro-order-check (2 known), `repro-wiring-selftest.ts --self-check` exit 0 (the earlier exit 1 was a wrong file name, no missing module).

Edit helper (scratch, uncommitted): C:\ts3wt\release-tests-fix5-1231-scratch\ed.js (ins/step/save/q).

**Owed after the fold into merge/clouding-final-1231 (2026-12-31):** bugfix/release-tests-fix2-1231 is not merged yet. fix5 removed the duplicate trip-wait-stuck job in favour of the one in release-5-misc-ea (present here with the `ts3fixes:` keys from fix4; fix2 carries its version too, compare them when merging). No release queue may run before fix2 is merged.
