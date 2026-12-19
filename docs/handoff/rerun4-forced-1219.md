# rerun4-forced 12-19 handoff (branch bugfix/rerun4-forced-1219, from d4eaa98801)

## Platter / srm3 (done, repro + verdict script changed; no game run)
- The chain verdict "PASS: steps done (no watch)" never judged "nothing missing, nothing late": that is save-removal-verdict.ts --timers (manual).
- Run on the rerun4 day logs (van make 12-14, fix make rerun2): verdict FAIL: "1 household Sims reset by the load" (fix arm 1 household + 25 other, reference 0/0) and "not the same meal" (fix arm: platter id equal before/after, but the ObjectId of @type:ServingContainerGroup read after the wait is 0xf1b5... vs 0x4ded... before, so the IsSpoiled=true read may be another meal; van arm same object).
- Timers fine: food 603 (ref 603), hour 71 662 (661), birth 722 (721). Plants grew, no names lost.
- Harness bug found: verdict MEAL regex knew only add_platter {"census":true}; the repro emits {"census":true,"home":true} since pk2, so every arm read "not the same meal" (fixed, self-check cases added).
- Repro now fails itself: step 12/88 keep+mustMatch the meal ObjectId, step 11/87 keep+mustMatch the platter id, final census mustMatch "reset_household":0, plus a read-only sim_gone_load step after it (failed types).
- rerun2 empty platters: census read the active Sim's lot while Gale was at the hospital (sim_where "Have Baby at Hospital"); fixed by home:true (inferred).
- Open: is reset_household 1 real (our alarm names Ts3Fixes.* in the save) or load noise? One rerun of srm3-day-fix-removed + van with this repro decides; sim_gone_load types show it. Possible v0.3.6 blocker until then.

## NOT done (context): showerpeeplan, hh-stairlanding
- showerpeeplan-fill: step 4 needs a list_objects of BathtubShowerModern on the active lot; make it create/pick any shower/tub (Baseline-SV-Spring active lot has none) - check ForcedReproHandlers/add_object handler for a placeable shower, then do_interaction on the picked type.
- stairwaitendhh-landing: off arm 9550=0; force the jam (teleport household Sims to the landing; teleports of test-only Sims in agent code); read 9549/9550 in both arms.
