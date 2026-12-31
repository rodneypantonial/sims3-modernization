# release-tests-fix5-1231

Audit fixes to six test queues. Test files only, no game run.

## Done
- clouding-off-l2-1231-ea: timeoutMin 95 both jobs. l2-npc-save-off judged from its 45 steps: the three kCloudedGeneric* switches are off as shipped and read back; recloud-out, placed objects and the catch-up line are preconditions with hollow texts. No job proves the household replay exemption (CloudedCatchUp CxRun household exit): household lots never cloud.
- slcancel-leftover-1230-ea: dialog_expect repeated before original steps 10, 25 (drain) and 11, 23, 33 (mid); timeoutMin 105 / 125.

## Left
3. recloud-commit-stamp-1230-ea: timeoutMin 55/90/90/90 (now 20/30/30/30); new-1, new-2 require `recloud-stamp: lot=0x[0-9A-F]+ result=decided ` (1); check how jobs turn on kCloudedRecloudStampDecide and read it back (logRequire has the `settings on` line; job ini does not set it).
4. recloud-commit-sizes-rerun2-1230-ea: smoke 55, release-1/-2 90; note in both queues: stamp and sizes pinned to the same asi; sizes then stamp run last and alone (today: sizes pins clouding-final-1229, stamp pins recloud-commit-1230).
5. trip-hold-port-1228: prefix `ts3fixes: ` on two required `^travel-hold:` keys (hooks in, board ok; the audit said three, only two found) and the `^save-guard: notice` forbid, plus regexCases; timeoutMin 140; in repro save-trip-hold-sv add `dialog_expect` before 13, 21, 25, `CloudedBornCheck hold` after step 14, `status` (mustMatch `cloudedborn: status left [1-9]`, hollow) before 21. The repro is shared with save-trip-hold-1222. Hold clears at world end (CloudedBorn.cs sCbHold).
6. trip-short-wait-1228: job trip-wait-stuck adds nothing beyond the one in release-5-misc-ea on bugfix/release-tests-fix2-1231 (793aacbec2, not merged here): prefix its note `SUPERSEDED by ...` (queue.ts still runs it). trip-wait-slow: dialog_expect before steps 12, 21, 26.
Then per queue: JSON parse, fix-repro-check, fixes-require, repro-order-check, repro-wiring --self-check, test-audit --at.

Edit helper (scratch, uncommitted): C:\ts3wt\release-tests-fix5-1231-scratch\ed.js (ins/step/save/q).
