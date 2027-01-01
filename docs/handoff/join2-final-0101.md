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
