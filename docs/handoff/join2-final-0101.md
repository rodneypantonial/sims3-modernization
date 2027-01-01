# join2-final-0101: merge stopped at context limit

Worktree `C:/ts3wt/join2-fixes-0101`, branch `merge/clouding-join2-final-0101` from 16435757b4. Merge of 44a2b4f8dc
(bugfix/frozen-requeue-r7-fold-0101) is IN PROGRESS (MERGE_HEAD set), nothing committed or pushed. Merge bases: a71324fbe3 and
62eceabda3. Do not `git merge --abort`: resolved files are staged.

## Done (staged)
- All `mods/` conflicts. HEAD kept: CloudedRecloudNpcCancel (`t0` line restored, RtCheckWhole needs it), CloudedRecloudTrigger
  (RtCheckWhole already starts the budget after the scan; theirs' unused `scan0` line removed, so theirs' "recloud: sim-check over"
  log line is gone: grep tools/ and repros for it), CloudedVisitorClear, StrayCap, PatchHandlers (theirs adds no name).
  CloudedSecondMark: theirs' `next` index with HEAD's `RcGame`.
- `tools/harness/repros.json` (2424 rows): 16435757b4 already had 7 duplicate ids (visitor-count-ap/bp, visited-lots-*-sv,
  census-bp*, clouded-frozen-requeue-bp; appended stale copies). Kept the first copy (the one `find` runs), then keyed 3-way with base
  a71324fbe3 after normalising all three with JSON.stringify(,null,2). Five rows conflicted (visited-lots-townie/child/census/
  household/reload): took ours. Check no row from 62eceabda3 that ours removed came back.

## Second agent (2027-01-01)
- Decided 2027-01-01 (main session): a Sim-held lot from the feed is marked "(stays)" and r7 does not queue it again (RecloudCore.cs:1376, DesimReturn.cs:243); only a timed-out check requeues it, the auto trigger (on by default) brings the others back.
- Pre-state patch: `C:/ts3wt/_selftest-logs/j2f/staged-before.patch`. Resolver scripts: `j2f/c.py` (parse), `d.py`, `r.py` (already run).
- Resolved and staged: PLAN, docs 416, 51, ai-usage, change-ledger (union); allow.txt, selftest-all (ours, no theirs-only suite);
  reach-check, repro-loop, repro, repro-wiring-selftest (union, not run); three queue JSONs (ours, parsed).
- `notSent` now resends any command on "previous request still pending" (join2 rule), so r7's save_game assert is flipped to true.
- Still open: queue.ts (2 hunks), save-matrix.ts (17 hunks), builds.json, docs/index.md, reservation row ledger-887.
  queue.ts/save-matrix.ts hold two different `pend.extra` designs: join2 = side names `held`/`held-check`/`second-check` with
  `--extra <name>` and `reloadLoad` (re-reads PENDING, hollow); r7 = `{save,...}` objects from `--recloud-first`, `reloadSides`,
  `--extra <index>`. Both must survive: dispatch on the entry type or rename r7's key (e.g. `more`), keep both self-tests.
- docs/51 has two `## 887.` headings (other-Sims and page-in hold), both from HEAD; also older dups 207, 640, 783, 809, 874, 958,
  1060. Check before adding the ledger-887 row.

## Open
1. Conflicts: PLAN.md, docs/416, docs/51, docs/ai-usage.md, docs/index.md, change-ledger 2026-12.jsonl, docs/data/builds.json
   (keyed driver with base a71324fbe3: 2 rows conflict, ts3native.asi/ini.frozen-requeue-contract-r2-1230),
   tools/harness/{queue,reach-check,repro-loop,repro-wiring-selftest,repro,save-matrix}.ts, three queue JSONs, tools/selftest-all.ts,
   tools/selftest/oldframes/allow.txt. Merge conflictstyle is diff3 with nested virtual-base markers.
2. docs/data/registry-reservations.json: add row ledger-887 (docs/51 section 887 is this fix); check counter slots / doc numbers.
3. Lost-lines script over mods/ and native/ (both parents since merge base).
4. Commit, builds (fx 167/169, native Steam/EA/retail, Steam native selftest), suites, check-docs-code (4 hits in docs/drafts),
   switch-evidence (292 FAIL: compare at a71324fbe3; is it in selftest-all/gate?), push to dev only.
5. bugfix/npc-trip-minors-0101 was not on dev at 2027-01-01: re-check; if green run `git merge-tree` and report conflicts only.

## Answers so far (read from code, not run)
- Endless requeue: no. SaveAllCore.SecondRequeue (CloudedSaveAll.cs:53) stops at kWalkRetries=3 per lot over all reasons;
  sCb2Tries clears only in Cb2Reset and on world change (CloudedSecondMark.cs:35,190); 10 s gap kSecondRetryGapUs. NPC cancel
  (RtNcCancelNow) is sent only by the trigger's pre-check, not by the feed.
- Limit in force: yes, same line, CloudedSecondMark.cs:199.
- Step limit: Cb2Step runs inside the kFrame scope (CloudedBorn.cs:3152, :3261); the op's commit check is RtNpcHold(lot) with
  RtCheckWhole / RtCommitUs (CloudedRecloud.cs:2183, :2284).
- Behaviour note: join2's RtStay / RecloudCore.GameStay (RecloudCore.cs:1376, DesimReturn.cs:243) turns a Sim hold of a feed op into
  "(stays)" unless it ran out of time, so the feed does NOT requeue Sim-held lots (r7 alone did); they stay for the auto trigger.
  Where the trigger is off they stay loaded. Both designs kept as they are; decide if that is wanted.

## Third agent (2027-01-01): merge committed (92f898051e, pushed to dev)
This section supersedes "Still open" and "Open" above for items 1, 2 and 4 (commit, fx/ag builds).
- fx167, ag167, fx169, ag169: rc 0 (`C:/ts3wt/_selftest-logs/join2-final3-0101-*`).
- queue.ts and save-matrix.ts: join2's version whole. r7's versions: `_selftest-logs/j2f/queue.r7.ts`, `save-matrix.r7.ts`.
- Reservation row ledger-887 copied from the main checkout. It names the page-in hold (pagein-hold-ledger-1231), not r7.
  The other-Sims `## 887.` section has no row and was not renumbered: main session decides (`registry.ts reserve ledger`).
- Step 2, not ported yet: r7's `queueLoad` (save-matrix.r7.ts:380-400, 6 call sites) loads every save path's save again
  (`--extra <index>`, `reloadSides`). The queues using `--recloud-first` parse the same under join2, but r7's own
  `clouding-savematrix-frozen-requeue-quiet-town-1231` (NOT RUN, wanted before the fold) and
  `clouding-savematrix-recloud-frozen-1229` then reload fewer saves. No queue logRequire names the extra loads.
  To do: port under an own name (e.g. `--path-loads`, sides `path0..`) and add it to those two queues only.
- Checks running at handoff: `_selftest-logs/join2-final3-0101-checks.sh` (suites, self-checks, check-docs-code,
  native steam/ea/retail via `join2-final3-0101-native.cmd`), logs with the same prefix.
- Step 3 script `_selftest-logs/join2-final3-0101-s3.cjs` (repros ids, lost lines, union dups): it crashes-noisy on files
  that are new since a71324fbe3 (stderr "exists on disk, but not in"); run with 2>/dev/null and read the stdout.
- "recloud: sim-check over": no hit in tools/, mods/, native/ was confirmed yet (grep output lost); re-run the grep.
- notSent and save_game: not verified. Find where "previous request still pending" is raised (not in mods/ts3agent/src).

Step 3 script output (after the note above): repros 2424 rows, no duplicate ids now; it printed no duplicate ids for
16435757b4 either, which does not match the "7 duplicate ids" note (not explained). Union files: no new duplicate rows.
Lost lines, NOT reviewed: lines added only by 44a2b4f8dc and absent from merged HEAD, mainly CloudedOtherSims.cs 44,
CloudedVisitorClear.cs 23, CloudedRecloudTrigger.cs 12, played.cpp 8, CloudedOtherSimsCore.cs 5; 1-3 each in nine others.
None listed for 16435757b4. Full list: re-run the s3 script. Review these before the fold.

Checks finished 11:16: frozenrequeue, recloud, recloudtrigger, savebarrier, simrows, householdexempt, frozenpageout,
icguard, cloudedini, ea-ini, repro-wiring, queue-wiring, save-matrix, queue self-check, check-docs-code: all rc 0.
INVALID: the rows native-steam / native-ea / native-retail. `join2-final3-0101-native.cmd` was copied from the wrong
script (join2step-ea.cmd): it ignores the argument and built this worktree's EA selftest three times into
`_selftest-logs/join2step-ea/` (overwriting that folder's files). Steam and retail native and the Steam selftest were NOT
run. To do: copy `join4-native.cmd` instead, point its `cd` at this worktree, run steam, ea, retail.

## Fourth agent (2027-01-01): open points

- save_game resend: no change needed. "previous request still pending" is raised only by `mailboxSend` (tools/probe/agent.js:351),
  before the request is written, and the probe server posts once per call under `agent_lock` (ts3probe.py:750). So a save_game
  that got this answer was not and will not be carried out. An earlier save_game that got "no reply" is another call and is
  never resent.
- "recloud: sim-check over": no hit in tools/, mods/, native/, PLAN.md.
- "7 duplicate ids": not reproduced. repros.json has no double id at 16435757b4 (2421 rows), 44a2b4f8dc (2228), a71324fbe3 (2218)
  or the merge (2424). No row was lost to it.
- Duplicate rows in docs/51, docs/ai-usage.md, change-ledger 2026-12 and PLAN.md: none new.
- The other-Sims `## 887.` is now `## 890.` (row ledger-890). It had no V-/I- ids and no reference pointed at it.

### Lines only r7 (44a2b4f8dc) has that the merge lacks

All other listed lines were already in merge base 62eceabda3 and r7 did not change them; later join2 commits rewrote them, so the
3-way merge took join2's version. Checked by line and commit subject, not behaviour by behaviour.

| Block | r7 | Merge | Verdict |
|---|---|---|---|
| CloudedOtherSims*.cs (58 lines) | shared base | newer other-Sims code (2b3c84d433, 0e33cc89cc, 53ff7ac465; role and service stubs are now built) | replaced on purpose |
| CloudedVisitorClear.cs (22 of 23) | shared base | join2 version | replaced on purpose |
| native played.cpp, played-test.h | shared base | 5 askers `kPlAskers` instead of 4 (89c300dfb1) | replaced on purpose |
| HbSailLive, ScopeCore, DesimSave, Instantiator (1 each) | shared base | join2 version | replaced on purpose |
| CloudedRecloudTrigger.cs (12; 5 r7-only): 8 ms budget starts after the Sim scan | own | `RtCheckWhole`: budget from `t1`, after the list; late = "(retry)" and more time next try | same behaviour |
| same, log "recloud: sim-check over" | own | log "recloud sim-check caller=... held=... limit-us=..." | replaced (every check is logged) |
| CloudedRecloudNpcCancel.cs, CloudedVisitorClear.cs:416 (`t0` inlined) | own | `t0` kept and passed to `RtCheckWhole` | same behaviour |
| PatchHandlers.cs:153 names list | own line | every r7 name is in the merged list | nothing lost |

No lost fix found, so nothing was put back.

### Still open

- Point 4, `--path-loads`: not started (context limit). r7: `queueLoad` and the `--extra <index>` branch in
  `_selftest-logs/j2f/save-matrix.r7.ts` (380-400, 1134-1269, 1336-1378), `reloadSides` in `j2f/queue.r7.ts`. join2's `--extra`
  takes a side name (save-matrix.ts, `if (values.extra)`), so use other flag names, and add it only to the queues
  `clouding-savematrix-frozen-requeue-quiet-town-1231` and `clouding-savematrix-recloud-frozen-1229`.
- The earlier native-steam/ea/retail logs (`join2-final3-0101-native-*`) are invalid: each compiled the EA selftest only.
  Real builds: `_selftest-logs/join2-final4-0101-native-*.log`.

Native builds on 1fcbd0e5cb (2027-01-01), all rc 0: Steam `build.cmd` (Steam selftest "selftest ok", no stall), retail
`build-retail.cmd`, EA asi and EA selftest ("selftest ok", `_selftest-logs/join2-final4-0101-native.cmd ea`). Logs
`join2-final4-0101-native-{steam,ea,retail}.log`. The suite run of 10:52-11:14 stands (no suite source changed since). Only
`--path-loads` is left.

## Fifth agent (2027-01-01): npc-trip-minors and the Jig test tooling

- Merged bugfix/npc-trip-minors-0101 @ afadca5263 as 83b93e782e: no conflict, no added or removed line of either parent lost.
- Cherry-picked the 14 Jig commits (af9c1fe379 .. 29ff269e19), harness and docs only; mods/ and native/ unchanged by them, native/
  unchanged against 5273da479b, so the native builds above still stand.
  - queue.ts: join2's three lines kept, `noRoutes` added. Union in the change ledger, ai-usage, index and PLAN.
  - Left out: the Jig note in docs/handoff/savematrix-camera-ring-1231.md (that doc is not on this branch).
  - docs/data/fix-ledger.jsonl is as before the picks: the merge had brought in one row of another lane.
  - docs/51 and docs/1016 are not touched by the picks, so no new double section numbers.
- Checks: `_selftest-logs/join2-final5-0101-checks.sh`, results in `join2-final5-0101-summary.txt` next to it.
- Left: `--path-loads` (another agent's branch), full selftest, gate, game run.
