# lostsim-petregex-1223: pet-recreate repro, after rerun2 (2026-12-23)

Rerun2: both arms FAIL at save 1, `save_result {"state":"ok"}`. The pet repair never ran: the save repairs only bodies our code lost
(sDs claims, sFt4Desc far records), and pet_break only destroyed the body. Harness fault. pet_break now books the pet in
sFt4Desc and sUhNoPh (301256a59f); package ts3agent.package.lostsim-petregex-1223b.

Start: node tools/harness/queue.ts tools/harness/queues/pet-recreate-rerun3-1223.json (not armed)

Unverified (read in code, not seen live):
- IsValidDescription stays true for a pet with empty outfits (pet_break reports valid_desc and the repro requires it).
- Save 2: the reset (Instantiate at the door) fails for this pet, so the save is refused.
- DsPetTick rebuilds in the 10 s unpaused window; save 3 written; pet_state still finds the pet after the reload.
- The injected far record has no sFt4 record and stays in sFt4Desc after the rebuild.
- Product gap: a household pet left bodiless by something other than our code is not looked at by the save.
- PetStock.cs human-stock review leads (own[0], face/skin CC, yield in a save): not looked at, outside this repro.

Owed: node tools/selftest-all.ts (only tools/selftest/petbreak ran; the second fold needs a quiet machine).

Rerun3 (both arms FAIL, triaged 12-23): our DeSim guard refused as intended (`desimsave: save REFUSED, no Sim for Dusty Dog`,
household-lost=1); the repro's refused `save_game` steps lacked `expectRefused`. Fixed in repros.json, lint in repro-loop.ts.
Next: `pet-recreate-rerun4-1223` (same builds, about 16 min). The rebuild itself (recreatelostsim) is still unproven.
