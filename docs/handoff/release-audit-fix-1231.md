# Handoff: chain-audit part 2 test fixes (2026-12-31)

Source list: lane note chain-audit-part2-1231. Branch bugfix/release-audit-fix-1231.

Done: 37 (29c469fdbd), 39 + 40 (6ea1900f93), 41 (no change needed), inside-day steps 17 and 25 plus a new `recloud-rhstay paged=False` step (c3051a74a5).

inside-day, left (from code, not run):
- Poll race: rhnpc has no test hold, so a job that ends before the first recloud-poll is re-sent. It can then fail a good build, never pass a bad one. Earlier logs show re-cloud stage=done 0.3-1.8 s on other lots (probe-out/china-fix2l-4c30.log).
- Step 21 `asked N started M` still accepts 0 0; the new rhstay step carries the page-in proof.

Open, not edited:
- 42 (homes-at-load China / France / su-ea logRequire `vacant=1`, China note). Read so far: the line is CbRulesLine (CloudedSpecial.cs:212), printed at the born mark (CloudedBorn.cs ~835) only when VacantRow and CbVacantOn (CloudedBorn.cs:705). Travel homes stay loaded, so the line would come from the SV games these jobs start with [inferred]. Check CbVacantOn and a recorded run before adding it. Queue: tools/harness/queues/homes-at-load-1231-ea.json (logRequire near line 500); su-ea is in another queue file.
- City hall `pick_lot` 1000 m lot existence (6ea1900f93): not checked.
- regexCases on the four rhcloud jobs (`status left`, `recloud-auto: on`, three in inside-eject) and the unused `rh-keep` case of cityhall-on: not checked.
- 33-35 and resortstaff-keep: next agent.
- test-audit.ts on rabbithole-cloud-1231-ea and rabbithole-resort-1231-ea: not run.
||||||| 91484df4e7
Not done, step A: epvenue-second-newgame rewrite (queue epvenue-second-newgame-1231-ea, repro
clouded-epvenue-second-newgame-sv; queue note and offOnPurpose name Central Park, recheck both).
- Rule: at least one venue goes out and comes back complete (hard), refusals allowed by name, none out = HOLLOW, later
  steps use a venue that did go out. Since 1ca6edb1bf a venue within 330 m or with an NPC on it or heading there is refused.
- Refusal texts: not yet located. See commits d41a97bf8d, a8f33b3d3c on bugfix/recloud-gap-1231.
- Steps (1-based) tied to Central Park (0x7D6F001A00D62480 = 9038443088839058560): 15-19, 23, 24, 30, 32, 36, 39, 45-47,
  50, 51. Step 24 is HOLLOW only for festival reasons. Steps 12, 23, 36 have sameMaxS = maxS.

Not done, step B (coordinator, own commit):
- New queue tools/harness/queues/release-route-sample-1231-ea.json: smoke, route-sample-npc, route-sample-walk copied
  from route-sample-1230-ea, packages clfinal1231d-ea169, trigger ON.
- route-sample-npc logRequire `^ts3fixes: recloud proof: lot=0x[0-9A-F]{16}( kCloudedRecloudFarRoute=[0-9]+)? kCloudedRecloudRouteCross=[1-9]`: 1,
  regexCases from proof-j3-1231-ea.json. HOLLOW: no sampled release, NPC cancelled, trip over first. FAIL: released lot
  committed without the RouteCross line, NPC lost or not arrived, census differs.
- proof-j3 home rule: tighten to `out home=1 ` with regexCases; first confirm the log text in
  C:\ts3wt\clouding-final-1231\mods\ts3fixes\src\CloudedRecloudTrigger.cs lines 920-930.
- test-audit.ts on both queues. Report the new queue name so it goes on the release list (do not edit _selftest-logs).

Notes:
- resortstaff-smoke: with the trigger on, step 14 fails if the resort goes out by itself (owned-lot exemption not checked).
- masterpush step 21 needs pending 0; it runs while paused, so the trigger cannot take there.
Step A, epvenue-second-newgame rewrite: done in edf1ed978a (keeps whichever EP venue goes out), not run in game. Queue epvenue-second-newgame-1231-ea, repro
clouded-epvenue-second-newgame-sv. Design notes:
- Rule: at least one venue goes out and comes back complete (hard), refusals allowed by name, none out = HOLLOW, later
  steps use a venue that did go out. Since 1ca6edb1bf a venue within 330 m or with an NPC on it or heading there is refused.
- Refusal texts: not yet located. See commits d41a97bf8d, a8f33b3d3c on bugfix/recloud-gap-1231.
- Steps (1-based) tied to Central Park (0x7D6F001A00D62480 = 9038443088839058560): 15-19, 23, 24, 30, 32, 36, 39, 45-47,
  50, 51. Step 24 is HOLLOW only for festival reasons. Steps 12, 23, 36 have sameMaxS = maxS.

Not done, step B (coordinator, own commit):
- New queue tools/harness/queues/release-route-sample-1231-ea.json: smoke, route-sample-npc, route-sample-walk copied
  from route-sample-1230-ea, packages clfinal1231d-ea169, trigger ON.
- route-sample-npc logRequire `^ts3fixes: recloud proof: lot=0x[0-9A-F]{16}( kCloudedRecloudFarRoute=[0-9]+)? kCloudedRecloudRouteCross=[1-9]`: 1,
  regexCases from proof-j3-1231-ea.json. HOLLOW: no sampled release, NPC cancelled, trip over first. FAIL: released lot
  committed without the RouteCross line, NPC lost or not arrived, census differs.
- proof-j3 home rule: tighten to `out home=1 ` with regexCases; first confirm the log text in
  C:\ts3wt\clouding-final-1231\mods\ts3fixes\src\CloudedRecloudTrigger.cs lines 920-930.
- test-audit.ts on both queues. Report the new queue name so it goes on the release list (do not edit _selftest-logs).

Notes:
- resortstaff-smoke: with the trigger on, step 14 fails if the resort goes out by itself (owned-lot exemption not checked).
- masterpush step 21 needs pending 0; it runs while paused, so the trigger cannot take there.
