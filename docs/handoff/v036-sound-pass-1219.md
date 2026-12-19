# v0.3.6 sound-pass review (2026-12-19 night)

Branch `bugfix/v036-sound-pass-1219` (from `bugfix/v036-forced-shower-stair-1219` @013dbb0ae5). Redemptor's static review, PR #3 comment 7865881103, checked in the queue, repros and code.

## Done here
- showerpeeplan regex (claim 1, TRUE, severity a): ts3fixes lines reach ts3native.log as `ts3fixes: <text>` (native/ts3native/userdiag.cpp:725 `Log("ts3fixes: %s", t)`). The queue rule `^showerpeeplan: ...` could never match. Evidence: the run of rerun5sh-shower-1219 read `FAIL early: log /^showerpeeplan: .*fills the bladder too/ 0 lines` and the child stopped, which is why the job is VOID ("[RouteAsync] on but /native did not answer"): the early FAIL stopped the game, so /native had nothing to answer. Not a game fault.
- showerpeeplan-off PASS in that run is vacuous: the forbid used the same unprefixed regex.
- New queue `tools/harness/queues/v036-steam-v036rc3-rerun6sh-1219.json` (rc3 pins, agent v036rc3sh): showerpeeplan-steam (prefixed plan line + fill line `bladder fills in` + ShowerShareCheck `bladders filled in a shower [1-9]`), showerpeeplan-off-steam (prefixed forbids), hh-stairhold-steam. regexCases on real wording.
- Repro `stairwaitendhh-hold` (claim 2a, TRUE, a): `stairwaitendhh` gates nothing since 6dd5dd46f (StairDup82.cs:115,138 test only `stairwaitend`), so the old off arm could never be 9550>=1. Off arm is now `stairwaitend` off: `hold_stair_wait` must answer `armed:false ... invalid handle` (StairHoldHandlers.cs); on arm waits `waitUntil simMinutes 6` (maxS 300, sameMaxS 60).

## Still open (not done, context)
- v036-npcstall-venue-steam: add profile fixesRequire `npcloopexit_let_through>=1,npcloopexit_errors<1`, logRequire `^ts3fixes: settings on: (.*, )?kNpcLoopExit(, |$)`, npcstallend line (claim 4, b). Let-through within 900 s is inferred.
- v036-smoke-steam/-ea: logRequire `kBuffGridInPlace` settings-on, BuffGridTickCheck after fast play (claim 5, b).
- v036-hh-stairlanding-*: mustMatch `level 0 hidden` on HiddenRoomCheck (on arm), `errors 3449=0;`, a release-defaults twin job (claim 6, b).
- v036-hh-privacyshoo-ea: off/on arm regexes with sim-min bounds (claim 7, b).
- showerpeeplan-off needs the would-counter 4761 (not exposed by ShowerShareCheck; needs a ts3fixes change). Off arm proves only "no line"; the on arm shows the hook is reached.
- mood panel (bugfix/buffgrid-forced2-1219), moveflagkeep (mfk-two-groups-1219): not reviewed here. srm3-* (platter) belongs to the "Triage platter srm3 FAIL" agent; nothing changed here.
- verdict.ts:165 hollow-wins fact (claim in 2): not changed.

## Update (second agent, 2026-12-19 21:00)
- Chain mfk-two-groups-1219 was WAITING (not started). Removed gateWaived from v036-steam-v036rc3-rerun6sh-1219.json (88d44d8b37). queue.ts now refuses it without a gate pass for the branch head.
- Gate (base release/0.3.6, log .claude/gate-sound-pass-1219.log): selftest PASS (143), mutation not required, docs PASS, test-audit PASS; FAIL build+queues only: "builds.json gained no row naming v036-sound-pass-1219" (mods/ts3agent hold_stair_wait change comes from the base branch; register the agent build with `builds.ts register --lineage` under this lane name or gate against the right base) plus 4 dry-run crashes of rerun4/5sh/6sh queues (read a dirty tree while repros.json was being edited; rerun gate on a clean committed head). Chain not armed to run: do NOT arm without a gate pass.
- Done: npcloopexit-venue last step now requires `npcloopexit_let_through>=1, npcloopexit_errors=0` (regexCases on real/non-matching); npcstall job logRequire kNpcLoopExit settings on; stairwaitendhh-landing off arm = stairwaitend off (stairwaitendhh gates nothing), off mustMatch 9549=0/9550=0/errors 0, on-arm HiddenRoomCheck `level 0 hidden`, StairWaitEndCheck `errors 3449=0;` (format of StairWaitEndCheck result UNVERIFIED); privacyshoo-ea job off/on regexes with sim-min bounds. rc3 queues dry-run 0 errors.
- Still open: smoke buffgrid (add kBuffGridInPlace settings-on logRequire + BuffGridTickCheck mustMatch), mirror all queue edits in rc4 queues (merge/v036rc4-1219), mfk and mood panel review (not done), off-arm would-counter 4761 (needs ts3fixes change: expose kShpPlanWould in ShowerShareCheck; not done), shower-stair-forced verdicts (not read).
