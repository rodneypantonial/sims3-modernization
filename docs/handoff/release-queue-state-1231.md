# Release queue state (2026-12-31, branch bugfix/release-audit-fix-1231)

## Done
1. epvenue step 42 needs `recloud reload-in lot={{venue}} ... census=equal` (only a load writes it; selftest case in
   tools/harness/fixes-require.ts). Also fixed: the repros regex lint failed at edf1ed978a (7 errors).
2. route-sample-npc / walk: lost-Sim check (FAIL) before the trip-over step; walk "never arrived" is FAIL.
3. proof-j3: four waits carry their own `oneFlip` reason; audit shows no V for that queue.
4. timeoutMin: resortstaff-smoke 125, resortstaff-keep 159, j4-sv-gates 185.

## Not done (context cap)
Step 5: test-audit `--at write` per queue after these edits, the queue / jobs / estimated minutes / findings table and
the chain split.
- Queue list: C:\ts3wt\_selftest-logs\release-queue-list-1231.txt (33 queues, 73 jobs; it holds audit output made
  before these edits: dead-switch 52, unregistered-pin 20, wait-progress 1 rows) plus
  tools/harness/queues/release-route-sample-1231-ea.json.
- Its wait-progress row is release-3-lotrepair-ea: not looked at.
- release-resortstaff-ea is on the list; release-resortstaff-rerun1-1230-ea is listed as excluded; rerun2 to rerun5
  do not appear in it.
- Chain order: pair-mismatch, bp-smoke, trip-wait-stuck, reload-world, spawnclear, save matrix, rest; 240 min per chain.
