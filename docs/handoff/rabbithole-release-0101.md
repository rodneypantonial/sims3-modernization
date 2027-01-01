# Rabbit-hole cloud: branch to join into the release (handoff, 2027-01-01)

Branch `test/rabbithole-jobs-0101`, worktree `C:\ts3wt\rabbithole-jobs-0101`. Nothing pinned, built for release or run in game.

## Contains
- `bugfix/rabbithole-door-0101` @ 6cfb1a98a0 and the four gap jobs (queue `rabbithole-gaps-0101-ea`, chain release-0101-18,
  agent ops `rh_onlot`, `rh_jig`, `rh_door`).
- Product diagnostic line `recloud rh door npc=N unseen, not held lot=0x..` (`CloudedRhCloudCore.DoorNote`, called in `RkBegin`):
  once per take-out that goes on with unseen NPCs at the door. No behaviour change. Job `rhcloud-door-npc` is HOLLOW without it
  for the last take-out of its lot.
- `test/rabbithole-inside-0101` @ 0217b25b78: queue `rabbithole-cloud-1231-ea` with smoke job, chain release-0101-17,
  test-audit warning, final-repin check of jobs added after the release table.

## Checked
ts3agent and ts3fixes compile (1.69, 1.67); suites rhcloud, rhinside, rhonlot, rhjig, rhdoor with mutants all killed;
fix-repro-check, final-repin, test-audit self-checks; test-audit on both queues leaves `unregistered-pin` (pins OPEN).
Known from the old base: `pw-stuck-save-sv`. No queue dry run, selftest-all, native build, gate or game run.

## Next
Merge into `merge/pagewriter-release-0101` after that branch's own checks have ended (`git merge-tree`: no conflicts at
5bc7b2571a). `C:\ts3wt\rabbithole-door-0101` holds an older, uncommitted partial join (door fix plus inside test at
64738d7bf6). Its extra `rh_inside check ... new=2` fixture lines were not pushed and are not here; take them if they are.

## Review findings (branch `bugfix/rhdoor-review-0101`, stopped at the context limit)
1. Fixed: a Sims-and-kept-objects-only born lot no longer runs the settle waits (`CloudedRhCloudCore.OnlySims`, used in
   `CbClearEnsure`). Decided from the lot's ids, so an object without its script still waits.
2. Partly read, not proven, no change. [verified, EA 1.69 IL] `StartWorking` and `FinishWorking` (the pay) are both called
   inside `WorkInRabbitHole::InRabbitHole`, so an NPC still at the door has no shift started. `ClearArea` already tries the
   far take first (`UdHandOff`; `FarCareer` models pay for a far record not at work). Open: what the stub path (`UdStart`)
   loses, and whether cancelling a leaving NPC skips `AfterExitingRabbitHole` cleanup.
3. Not checked: whether EA's reset takes a faded Sim off `ActorsUsingMe` (`CloudedRabbitHoleLive.cs` ~330).
4. Not checked: household honoree whose interaction targets the hall (`UdHeading`).
Also not done: job log lines for 2-4 in chains 17 and 18; ts3fixes / ts3agent compile; other suites; fix-repro-check,
fixes-require, test-audit.

## Review findings, second pass (same branch)
- Finding 4 / A: FIXED. `RkBegin` keeps a City Hall lot while a household, selected or unknown-scope award ceremony is booked
  (`CloudedRhCloudCore.AwardHolds`); NPC ceremonies do not hold. Refusal text `household, selected or unknown-scope award ceremony booked`.
  Not run in game. Risk [inferred]: a `CeremonyAwardInfo` carried over by world export without its alarm would hold that lot.
- Finding 3 / B (destroyed faded NPC left in `ActorsUsingMe`, ~`CloudedRabbitHoleLive.cs` 336): OPEN, not read.
- Finding 2 / C (what `UdStart` loses for a leaving NPC): OPEN.
- Job proof in chains 17 / 18 for A and B: not added.
- Checked: ts3fixes compiles (EA 1.69, Steam 1.67; ts3agent too before this edit); suite rhcloud 63/63, mutants 58/58.
  Not run: rhinside, rhjig, rhdoor, recloud, cloudedcensus, householdexempt, keepidentity, fix-repro-check, fixes-require,
  test-audit.

## Third pass, points 1 and 2 (same branch)
1. `DesimClear` off: safe, no change. [verified by reading] A household, selected or unknown-scope Sim with a queued
   interaction on the lot sets `OpenInteractions` (`CloudedRecloud.cs` RcFacts, with or without unloaddesim), which refuses
   in `RecloudDecide` whatever `DesimClear` is; routing there refuses as `PendingRoutes`; a booked ceremony refuses in
   `RkBegin`. Jobs must prove: such a honoree queued to attend, recloud asked, `recloud: REFUSED` with the open
   interactions or pending routes reason.
2. Stale ceremony: fixed. [verified, EA 1.69 IL] `CityHall.ImportContent` sets `CeremonyAwardInfo` with no alarm, and the
   record has no date. `RkBegin` now keeps only while `IsCelebrationActive` (alarm handle set); booking, start and cleanup
   maintain that handle. Log lines `recloud rh award record without alarm, not held lot=0x..` or
   `... honoree unknown, held ...` (first such record per session). Jobs must prove: a booked household ceremony still
   refuses with `household, selected or unknown-scope award ceremony booked`; neither new line appears for it.
3. Dead user reference: UNDECIDED, no change (stopped at the context limit). [verified by reading] `UdFade` calls
   `SetObjectToReset`, then `FadeOut(false, true)`; our code removes nothing from `ActorsUsingMe`. [inferred, method
   names only, EA 1.69 `Sims3GameplaySystems.il`] a rabbit hole adds users in `AnimateEnterRabbitHole` (near line 113159)
   and removes them in `AnimateExitRabbitHole` (near 113607); whether a reset or cancel reaches the removal is not read.
   Next: IL of those two methods and of the rabbit hole interaction's `Cleanup` / reset path, also for a leaving NPC.
   In-game decider: after `clouded-desim: fade sim=<unseen NPC at the door>`, ask the same lot out again. A dead
   reference answers `rabbit-hole cloud kept: 1 household, selected or unknown-scope Sim(s) inside` with no household
   Sim there; `recloud rh-keep lot=0x..` means the list was clean. Jobs must also read the list for a destroyed Sim
   before saving (`recloud-rhout` skips destroyed Sims today, so it cannot show one).

## Fourth pass: job proof and suites (same branch)
- a) `rhcloud-award-jig` (gaps queue): now expects the re-cloud REFUSED with `household, selected or unknown-scope award ceremony booked`,
  forbids both award note lines, jig once. Its page-out / page-in steps are gone (they cannot happen with a household ceremony);
  the jig through a page-out is no longer covered, `rhcloud-award-jig-out` still covers the page-in side.
- b) MISSING: no chain 17 / 18 job queues the honoree (`EventCeremonyCheck start <n>` is in none). Also [verified by reading]
  `RkBegin` runs before `RecloudDecide`, so with a booked ceremony the answer is the award reason, never open interactions or
  pending routes; the third-pass point 1 expectation cannot appear on City Hall.
- c) `rhcloud-door-npc`: after the fade line, asks the same lot out again; `Sim(s) inside` = FAIL, second `recloud rh-keep` = pass,
  no fade = HOLLOW.
- Passed with mutants: rhcloud, rhinside, rhonlot, rhjig, rhdoor, cloudedcensus, householdexempt, keepidentity, recloud.
  fix-repro-check, fixes-require, interaction-sweep-report, test-audit self-checks passed. ts3agent not touched, not compiled.
- Pins (`householdexempt/sites.json`): rabbit-hole counter and refusal text updated for `award`, `AwardHolds` line added (exempt).
  The stale pins came from 148cfea94f. Not run in game.
