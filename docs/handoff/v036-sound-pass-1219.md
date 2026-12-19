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
