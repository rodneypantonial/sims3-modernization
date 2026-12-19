# v036 forced shower + stair 12-19 (branch bugfix/v036-forced-shower-stair-1219, from 61cd41a93a)

## showerpeeplan-fill (repro edited, not run)
- Hollow cause (rerun4): no BathtubShowerModern on the Baseline-SV-Spring active lot (list_objects mustMatch hollow). rerun2: no "Judy Bunch" (already run-time picked).
- Now: buy_object {type:Shower, near:@type:Mailbox, free, must_place, label:forcedshower} before list_objects; do_interaction target @label:forcedshower. ShpNote (ShowerShare.cs:520) fires at the TakeShower line wait (ShsLine asks) when bladder low or urgent within kPeeSoonMinutes: set_motive Bladder -55 already does it.
- TODO: off arm (patches showerpeeplan/hh false, shower, expect no "showerpeeplan:" line, list_sims bladder), then on arm; job queue jobs v036-showerpeeplan-steam; verify "type":"Shower" product is IShowerable (showershare-force used it). Check shower route (open lot, no walls).
## stairwaitendhh-landing (not started)
- rerun4: precondition (Collins household) passed, off arm 9550=0 = jam never formed. Read the 9550 trigger in mods/ts3fixes (grep StairWaitEndHhCheck) for the exact wait (Sim asleep >5 sim-min on a stair wait), then force it: teleport/setup_sims to landing + go_here with four goals; consider a longer wait at fast speed, or push a stair interaction to a busy landing.
## Still to do
rerun queue (2 jobs, rc3 pins, copy from tools/harness/queues/v036-steam-v036rc3-rerun4-1219.json), dry-run, regexCases, selftest-all, gate-check --base release/0.3.6. Chain not started (another agent owns the game slot).
