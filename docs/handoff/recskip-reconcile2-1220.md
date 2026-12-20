# recskip-reconcile2-1220 handoff (WIP, stopped at the context cap)

Branch `bugfix/recskip-reconcile2-1220`, worktree `C:\ts3wt\recskip-reconcile2-1220`, base `test/ea-recskip-reconcile-1220` @3ca7d93e7.
Claim posted on PR #3 (issuecomment-7881481209). Source triage: `docs/handoff/recskip-rec-triage-1220.md` on `bugfix/recskip-rec-triage-1220`.

## Done
- Merged `bugfix/recskip-census3-1220` @5e39aae92 (contains census2 ee43e7aec and lotlimit-takeout 1a0828d4e; none were ancestors).
  PLAN.md by tools/agent-merge.cjs; builds.json by tools/merge-driver.ts after normalizing one reconcile row that was out of
  the saveDb format (2432 rows). Native files (clouded.cpp, clouded-recskip-ops.inl) and CloudedRecSkip.cs auto-merged: NOT compiled yet.

## Still to do (in order)
1. Repros `clouded-recskip-sv-pickold` / `-fixed` / `-playdel` (repros.json): they still carry the pre-census3 layout. Copy steps
   13-20 of `clouded-recskip-sv` (census3: mustMatch on census/pagein/status, pageout without inline page-in, then census,
   pagein, census, status outstanding 0) into pickold and fixed; playdel takes the census2 mustMatches on steps 13-17.
2. Picked-lots-only save compare. Design (smallest):
   - `CloudedRecSkip.RsPick` result line gets ` ids=0x..,0x..,0x..` appended (pick regexes in the queues are unanchored at the end).
   - pick step: `"keep": {"picked": ""}` (repro.ts keepVars; path "" = whole answer string).
   - lot-check.ts: new arg `only` (text; every `0x[0-9A-F]{16}` in it is a lot to compare; all other lots dropped from both
     counts before `judge`), self-test cases for match / non-match; `save_lot {lot:"all", same:"ref", only:"{{picked}}"}`.
   - playdel: replace `expectError same=NO` by (a) the playdelete step mustMatch `^recskip: playdelete lot=0x[0-9A-F]{16} obj=`
     (keep the lot as `{{deleted}}`), and (b) save_lot with `only:"{{picked}}"` and `expectError` on
     `same=NO .*fewer {{deleted}} (\d+)->` plus a picked-only compare that excludes the deleted lot passing (or check the
     error names exactly one lot, n->n-1). Note fillStep fills args/until/mustMatch only, not expectError: check repro.ts.
3. 0x090800218A79BDF0 (41->34): picked in all three runs. fixed and playdel (pick, skip=3): NOT in the fewer list. pickold
   (pickold, skip=9): 41->34 while the record census says 18/18 equal after page-in, and 2 of the 7 `orphan` lines are on this lot
   (save-check `orphans=7`). The save_lot count is every lot object, the census only record objects, so the 7 are non-record
   objects or the orphan children. NOT proven drift: a picked-lots-only compare across games will still flag it; that is the
   point of the pickold arm. If it fails again with only picked lots compared, look at the non-record census lines
   (census3 logs them) before calling it drift. Same-game reference is impossible here (the skip happens at the game-2 load).
4. Rebuild EA 1.69 set (portable MSVC, never clang-cl): native (version bump), ts3fixes; ts3agent only if the agent changed.
   builds.json rows naming this branch; queue `clouding-recskip-reconcile2-rerun1-1220-ea.json` (pickold, fixed, playdel),
   census2's logForbid regexes, version read-back regex + regexCases; dry run exit 0; fix-ledger row;
   `node tools/harness/lot-check.ts --self-test`, repro.ts / queue.ts self-checks.
5. Commit, push to dev. Do not run selftest-all / gate here (heavy lock); hand the commands to the orchestrator.
