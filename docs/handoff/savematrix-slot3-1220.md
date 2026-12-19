# Handoff: savematrix-slot3-1220 (triage of save-matrix-recloud-slot-rerun3-1219)

Branch `bugfix/savematrix-slot3-1220` from dev `bugfix/savematrix-slot2-1219` @cbfe08cba, worktree C:\ts3wt\savematrix-slot3-1220 (game-copy junction).
Run data: C:\ts3wt\savematrix-slot2-1219\probe-out\queue\save-matrix-recloud-slot-rerun3-1219-2026-12-19-*. Build cbfe08cba. No mod code changed: no build needed.

## sv-travel-in-recloud-slot: hollow repro (harness), guard right
- `23:02:44 recloud_free blocked: ... sim=Agnes Crumplebottom route=near (retry) | GoHereWithSituation {... "lot":"Lot 18446744073709551615" ... "refused_why":["lot: unknown scope (no household)"]}`
  then `ERROR hollow: situation_clear refused`. The target lot (House Plan B, 0x6C11001CBF267060) is fine; the BLOCKER's situation has no lot
  (Agnes' household was moved out by the repro's vacate_home at 23:01:44), so situation_clear correctly refuses. 9 s of maxS 240 used.
- Fix (done, WIP commit): recloud-free.ts, single-lot op + refused `routes to the lot ... (retry)` blocker = nothing ended, ask again every 1 s
  until maxS (like a party). Multi-home skip unchanged; non-route refusals still hollow at once. Self-check cases on the real Agnes line. Guard untouched.
- Risk: if her route never ends, hollow at 240 s. Next option then: run vacate_home after recloud_free, or pick a lot no vacated Sim routes near.

## sv-save-epvenue-pending-slot: hollow repro (repro order), not ours
- `23:06:46 step page_files {"op":"mark","world":"SunsetValley"}: ERROR ... 0 game folders under SunsetValley hold a new page of any lot (want 1)`.
  Rerun3 pauses straight after Play (23:06:41), so no re-cloud has written a page yet; the lotless mark (agent 3) assumed early re-clouds.
  CloudedBornCheck `savecomplete-hold` is the repro's own step, not a refusal. The ep-venue/born-second-pass lines are later steps never reached.
- Fix (done, WIP commit): repros.json moves the mark step to just before the main_menu step (before `away`); by then the queued re-clouds wrote pages.
- EvrReset (lotlimit-takeout 1a0828d4e, EP-venue state survives world quit): not the cause here (fresh game launch, no earlier quit). It may matter at
  the job's quit + reload (steps 40-46: venue must stay loaded, RcIsOut false). Not merged here; consider merging before the rerun.

## Done (2026-12-20 night)
- Queue tools/harness/queues/save-matrix-recloud-slot-rerun4-1220.json (both jobs, pins as rerun3, gateBranch bugfix/savematrix-slot3-1220),
  builds.json "reused by" notes (agent savematrix-slot2-1219-ea169, fixes gap2-rerun2-1219-ea169), dry run exit 0.
- fix-ledger 2 rows, docs/405 sec. 22. No new log regexes (regexCases copied from rerun3).
- Harness file changed: tools/harness/recloud-free.ts. Merge it into the main checkout only between game runs.
- selftest-all, gate-check, push, chain and PR #3 post: see the top line of the EA handoff (C:/ts3wt/_selftest-logs/rc4-ea-handoff.md).
