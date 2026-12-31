# release-audit-fix-1231 handoff (stopped at the context limit)

Source audit: lane note trigger-off-audit-1231 (main checkout memory).

Done:
- 9c47cf0e88, 68148c221c: audited jobs ON, save-mid sameMaxS 170, first true reasons.
- 10bbf66be7: dead-switch refuses one reason on 5 or more different repros (all queues) and "every re-cloud is forced"
  with no re-cloud op; wait-progress refuses sameMaxS over 90% of maxS. Both --self-check runs ok.
- cdd9f866d3: 31 jobs given their own reason. test-audit --at write on the 28 changed queues: no dead-switch V left.
  Reasons were written from compact step lists (commands, lot ids, notes), not full step args.

Open, needs a decision: test-audit exits 2 with 21 wait-progress V, all from the new 90% rule: those repros set
sameMaxS = maxS (or close) and count as changed since base. No wait in them lacks a guard otherwise. Real values need
a per-wait check that the polled text has no moving counter; setting 0.9 * maxS blindly only games the rule. As it
stands these queues would be refused at write/start. The other V (13 unregistered-pin, OPEN-ea169) are old. 1 J line:
chain ~401 min against a 240 min budget.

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
