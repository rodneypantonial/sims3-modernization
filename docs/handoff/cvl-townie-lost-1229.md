# cvl-townie-lost-1229 (bugfix/cvl-townie-lost-1229)

Scope: general gameplay only (Rodney 12-29); no work on rare faults.

## State, 2026-12-29
- rerun3 gave 0 of 2.
  - Townie job: test-step fault (visitorclear put picked a FarScene scene cast Sim), fixed in 6eb6cb5bb3.
  - Child job: Mortimer Goth has no body after `desimreturn: made`. Cause NOT proven; only a trace was added (build clouded-visited-lots-1229e). Do not relax the check or guess a fix. Ruled out: FarScene cast, school, home lot clouded. T4 far-hold unlikely [inferred].
- `unloaddesim` "G2: the save asks SaveScope" failed on this branch and passes on merge base 955fc05bdd [verified]. Cause: stale source-shape string, `DsNoHhOurs(s)` was added to the save-fade line and only `visitorclear/run.ts` was updated. Test string fixed; no code or build change. The suite is classed TIMING, so lane-mode selftest-all defers it: run `node tools/selftest/unloaddesim/run.ts` alone after touching DesimSave.cs.
- selftest-all incremental: 229 PASS, 0 FAIL, 75 TIMING deferred. Run alone, all pass: clearnpc, cloudedcensus, desimrefs, rhhousehold, savebarrier, savekept, unloaddesim, waitinglocals, visitorclear.
- Queue `clouded-visited-lots-1228a-rerun4-20261229`: dry run 2 of 2, 0 errors (asi/ini 1229b, fixes 1229e). Not run.
- Queues `clouded-visited-natural-1229` and `clouded-visited-nohh-1229b` are gated on bugfix/cvl-review-fixes-1229 and identical there; not repinned from here (they still pin fixes 1229c).
- Chain flag cvl-rerun3b-1229 acknowledged.

## Next
Lane gate, then rerun4.

## Lane gate, 2026-12-29
- First run on dedaf762f5 failed on two rows: no builds.json row under the lane name; 8 older queues pinned the superseded 1229c.
- Fixed: `ts3fixes.package.cvl-townie-lost-1229` registered (same file and commit as 1229e; no mods/native change since a1508692b5). The 8 queues repinned to 1229d with repin.ts and gated on this branch, the one that contains that build's commit.
- The merger takes these queue files over the copies on bugfix/cvl-review-fixes-1229.
