# release-tests-fix-1231 (test files only)

Branch `bugfix/release-tests-fix-1231` from merge/clouding-final-1231 @ 69f7842983. Nothing run in game, not pushed. Features stay ON.

## Done
- J4 queue: timeoutMin sv-gates 150, ip-water 260, tombs 160, timestatue 245, horsejump-ap 115. ip-water step 19 now needs a born lot out (HOLLOW otherwise). Tombs: save with lots out is not tested (said in notes). DestroyGate/SpawnGate noted as forced probe only.
- J5 queue: dialog re-arm before each menu reload (guards after step 6, masterpush and recskip after step 11), masterpush dialog 900 s, timeoutMin 115/100/80, recskip "mechanism only", hollow step numbers corrected.
- save-queue timeoutMin 125. J3 timeoutMin 245, RtCrossOn read back, proof lines for RouteCross, FarRoute, NpcCancel, TakeoutEndDefer (HOLLOW when absent).
- cloudedrecloudauto off confirmed for J4, J5, save-queue (queue.ts recloudAutoFor) and noted.

Timeouts: single waits were not cut. They are the values used across the repo and no run of these jobs gives measured durations; a failed hard wait ends the job, so the full sum is only reached when every wait is slow but passes.

## Risks
- J3 will likely read HOLLOW: the TakeoutEndDefer line needs a time-limit or frozen-timeout cancel, rare in play (last step).
- RecloudKeep is not proven by J3: no log line of its own.
- RtCrossOn read and the new log_match steps are not run.

## Left: second audit batch (none started, not verified)
- A. proof-shopstock-1231-ea, repro clouded-shopstock-proof-ea step 27 cannot pass: waits `recloud: recloud lot=`, code writes `recloud: recloud out lot=` (CloudedRecloud.cs:2419). until `^recloud: (recloud (out|refused) lot=0x6C11001AFEEEF710|REFUSED |FAIL)`, mustMatch `^recloud: recloud out lot=0x6C11001AFEEEF710`, fix both regexCases. Queue: iniBase game-copy/ts3native.ini.clfinal1231d-ea169, timeoutMin 45.
- B. proof-j6-1231-ea cloud-j6-aged-sv: re-arm dialogs (copy of step 1) after step 17 and before step 69. season-skip logRequire key, its regexCases and step 63 must allow the split-line `ts3fixes: + ` continuation, same for step 62 (`dt=`).
- C. cloud-j6b-ce-ol: cut only if cloud-fp-meteor-ol (proof-fireparty-1231-ea) gets every check it lacks (at least `cloudedborn: ce-catchup lot=0x[0-9A-F]{16} spawners=[1-9][0-9]* changed=1`), missing spawner HOLLOW. Else keep j6b and add dialog re-arm before its four world loads.
- D. cloud-fp-meteor-ol timeoutMin 90.
- E. proof-errortrap-1231: copy dialog re-arm (step 24) in before step 10.
- F. cloud-firedamp-sv step 9: waits 20 s, note says fire burns about 20 s; if so waitS 5.
- G. BornUrns is dead by design while KeepUrns ships ON (CloudedBornUrn.cs:35, Instantiator.cs:1353). Any step requiring `bornurn: mark pin` must require KeepUrns' kept-urn line; note BornUrns as fallback, not active.
- sv-proof-npccancel and cloud-fp-party-br: leave.
