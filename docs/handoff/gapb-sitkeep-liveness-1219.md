# gapb-sitkeep / gapb-liveness triage (2026-12-19)

Queue clouding-gap-b-1219 (EA, chain clouding-gaps-lenovo-1219, worktree @75a37317a). Branch bugfix/gapb-sitkeep-liveness-1219 from 75a37317a.

## gapb-sitkeep: hollow repro, fixed
- Evidence (job log, step 17): `FAIL: reflect_call until [...recloud out...] not met in 60 s: "recloud: recloud refused lot=0x6C11001AFEEEF710: a Sim a running situation names routes to the lot: sim=Marty Keaton route=near (retry)"`.
- The path under test was reached: ts3native.log has `ts3fixes: desimrefs: kept sim=Marty Keaton situation=HouseParty lot=0x6C11001B8B52BB30 home=1`.
- Cause: step 17 used a plain `reflect_call recloud:...` with a 60 s until. A party guest routing near the lot refuses it by design.
- Fix: step 17 is now `recloud_free` (maxS 180). For a Party it only asks again every second between routes; it never ends the party, and situation_clear refuses household, selected and unknown-scope Sims. No fix behaviour changed. The recloud_free at 75a37317a already handles this ROUTES refusal; the TIED part (bc0ec238a) is not needed here.
- Rerun: tools/harness/queues/clouding-gap-b-rerun1-1219.json (gapb-sitkeep only, pins as clouding-gap-b-1219), dry run exit 0.

## gapb-liveness: hollow repro, NOT fixed (needs a mod-side force op)
- The regex is fine: the hook fires every hour and the real lines match the format, for example
  `ts3fixes: liveness hour: checks 116 short 17 wakeT4 0 wakeT3 0 push 0 pushNo 0 vDraws 0 vWakes 0 ...` and up to `checks 1512 short 1413 wakeT4 0 wakeT3 0 ... vDraws 0`.
  wakeT3/wakeT4/push/vDraws stay 0 in every line. The forced wake never happened.
- Why (static, Liveness.cs LgFloor/LgVisits): short counts before the venue check, so `short` grows while `venue == null` (no community lot within 250 m of the viewers with EA demand >= 1) returns with no wake. vDraws only counts over `sFt4` T4 records. The farcensus at the end says `held=0 far=0`, so there were no T4 or parked Sims to draw from or wake. farstate at the start had held=21.
- The repro also waits instead of forcing: 4 x 240 s at fast speed is about 40 sim hours (Sun 11:00 to Tue 02:12), not 4.
- Next (mod + repro, an Opus lane): add a `LivenessOp` force op, for example `floor-force` (one LgFloor pass with a named venue near the household, T4 record armed first, as FarReproCheck `away-arm` does for F2) and `visit-force` (plan a T4 draw due now). Then the repro: arm T4 records, call the ops, and gate on wakeT4|wakeT3 >= 1 and vDraws >= 1. Make the venue or T4 precondition a `hollow` step. Household, selected and unknown-scope Sims stay excluded (IsPlayerDesc already does this).
- Until then gapb-liveness is not in the rerun queue: rerunning it as it is now gives the same hollow result.

## Remaining steps (not done here)
1. `node tools/selftest-all.ts` (0 FAIL; vanilla.ts --self-check fails while a game job runs).
2. `node tools/harness/gate-check.ts --base 75a37317a`.
3. Chain the rerun after the running chain: `chain.ts --after clouding-gaps-lenovo-1219` with clouding-gap-b-rerun1-1219.json.
4. autoshare the result.
