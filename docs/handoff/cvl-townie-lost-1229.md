# cvl-townie-lost-1229 (bugfix/cvl-townie-lost-1229)

Scope: general gameplay only (Rodney 12-29); no work on rare faults.

## State, 2026-12-29
- rerun3 gave 0 of 2.
  - Townie job: test-step fault (visitorclear put picked a FarScene scene cast Sim), fixed in 6eb6cb5bb3.
  - Child job: Mortimer Goth has no body after `desimreturn: made`. Cause NOT proven; only a trace was added (build clouded-visited-lots-1229e). Do not relax the check or guess a fix. Ruled out: FarScene cast, school, home lot clouded. T4 far-hold unlikely [inferred].
- `unloaddesim` "G2: the save asks SaveScope" failed on this branch and passes on merge base 955fc05bdd [verified]. Cause: stale source-shape string, `DsNoHhOurs(s)` was added to the save-fade line and only `visitorclear/run.ts` was updated. Test string fixed; no code or build change. The suite is classed TIMING, so lane-mode selftest-all defers it: run `node tools/selftest/unloaddesim/run.ts` alone after touching DesimSave.cs.
- selftest-all incremental: 229 PASS, 0 FAIL, 75 TIMING deferred. Run alone, all pass: clearnpc, cloudedcensus, desimrefs, rhhousehold, savebarrier, savekept, unloaddesim, waitinglocals, visitorclear.
- Queue `clouded-visited-lots-1228a-rerun4-20261229`: dry run 2 of 2, 0 errors (asi/ini 1229b, fixes 1229e). Not run.
- Queues `clouded-visited-natural-1229` and `clouded-visited-nohh-1229b` are also on bugfix/cvl-review-fixes-1229; here they are repinned to 1229d and gated on this branch (see Lane gate).
- Chain flag cvl-rerun3b-1229 acknowledged.

## Next
Lane gate, then rerun4.

## Lane gate, 2026-12-29
- First run on dedaf762f5 failed on two rows: no builds.json row under the lane name; 8 older queues pinned the superseded 1229c.
- Fixed: `ts3fixes.package.cvl-townie-lost-1229` registered (same file and commit as 1229e; no mods/native change since a1508692b5). The 8 queues repinned to 1229d with repin.ts and gated on this branch, the one that contains that build's commit.
- The merger takes these queue files over the copies on bugfix/cvl-review-fixes-1229.

## rerun4 follow-up, 2026-12-29 (WIP: NOT compiled, NOT selftested, no build, no rerun5 queue)
- rerun4 townie HOLLOW: `skipped none`, so every Sim fell to the first filters. [inferred] the born second-pass wait (a0d36634cd) re-clouds the homes and the NPC bodies go (`desimreturn: removed=` reaches 15 before put); rerun3 then had only a FarScene cast Sim (Victoria Andrews), excluded since 6eb6cb5bb3. 1228a, without the wait, listed 8+ townie candidates. Why no cast Sim passed in rerun4 is unknown; the new counts show it.
- Changed (test only): `visitorclear wake townie|child` pages in one clouded NPC home so desim-return makes a resident (new step before pause in both repros); REFUSED counts drops per first filter; `held why=seen` adds `seen-by=`; every desim-return make of a harness run gets a body watch (max 24 per load).
- child "seen": not proven (posture is a guess); the pick was not changed. `seen-by=` answers it.

### Left to do
1. Wait until no selftest-all / gate-check of quit-reload-join-1229 runs, then build ts3fixes.package, register `ts3fixes.package.cvl-townie-lost-1229b` (or next free) with the commit.
2. `node tools/selftest-all.ts`; `node tools/selftest/visitorclear/run.ts` (and unloaddesim/run.ts).
3. Queue `tools/harness/queues/clouded-visited-lots-1228a-rerun5-*.json`: copy of rerun4 (2 jobs), fixesPackage pins on the new build, gateBranch this branch; logRequire add `^ts3fixes: visitorclear put: (townie|child) sim=` and `^ts3fixes: visitorclear hold: taken ` with regexCases (check the real line prefix) so an unanswered run is HOLLOW; dry run.

## Forced scenario (Rodney 12-29: tests make the state, they do not look for it). WIP: NOT compiled, NOT tested, not dry-run
- `visitorclear wake` replaced by `visitorclear make <First Last>` (CloudedVisitorClear.cs VcMake): trims the born second-pass feed to that Sim's home, pages it in, desim-return makes the body; refuses household scope, no home, never clouded. `put` then takes only that Sim and makes him stand. Body watch logs `visitorclear watch: start sim=<name> id=N marked=True|False`.
- repros.json: townie = Gunther Goth, child = Mortimer Goth; `make` replaces the `secondpass` wait and `wake`.
- Queue `clouded-visited-lots-1228a-rerun5-20261229.json` written; its build `ts3fixes.package.cvl-townie-lost-1229b` does NOT exist yet.
- [inferred] Both Goths are NPC and born clouded in this save; if not, `make` REFUSES and the job is HOLLOW.

### Left to do (supersedes the list above)
1. After no selftest-all / gate-check of quit-reload-join-1229 runs: `node tools/setup/build-fixes.ts` (fix compile errors), copy to `game-copy/ts3fixes.package.cvl-townie-lost-1229b`, register that name (lineage cvl-townie-lost) with the code commit via tools/harness/builds.ts or tools/builds.ts.
2. `node tools/selftest-all.ts`; `node tools/selftest/visitorclear/run.ts`; `node tools/selftest/unloaddesim/run.ts` (they may check source shapes or `wake` strings).
3. Queue dry run (`queue.ts` dry-run), then the start-check functions read-only: only the gate stamp may be missing. Check the logRequire prefixes against the emitting lines (`VcSay`/`DiagLine` give `ts3fixes: ` [inferred from the older rows]).
4. Older clouded-visited queues pinned to 1229d: repin only if the gate requires it.

## Built 2026-12-29: lost body fixed, forced queue ready for the gate (supersedes the lists above)
- Build `ts3fixes.package.cvl-townie-lost-1229b` (sha256 6389dde783a0, commit ab47291220), compiles clean.
- Fix (path 1 of docs/handoff/child-body-force-1229.md, which is on branch docs/child-body-force-1229, not on this one): the desim-return window refuses NRaas only while the Sim has no body. No user switch (bug fix inside desim-return); test op `visitorclear oldwindow` runs the old rule. An allowed ask with a body logs `recover-return-allowed ... has-sim=1`.
- Forced ops: `visitorclear make <First Last>`, `put`, `oldwindow`, `body` (the made Sim's watch, 120 s). Household, selected and unknown scope refused.
- Goths as NPCs born clouded: [inferred] the played household is Vita Alto; docs/handoff/clouded-visited-lots-1228.md saw Goth Manor re-clouded and Mortimer faded by the unload de-sim.
- Queue rerun5 is now 3 jobs: townie, child old rule (body must go), child new rule (body stays, then the visitor-clear flow). `desimreturn: made` and the child put line are not log requirements (the preflight cannot check them); step checks cover them.
- Left: selftest-all on the head if not stamped, lane gate, run.

## Gate state at handoff (context cap), 2026-12-29
- Incremental selftest on 3239ac71ef: 229 PASS, 0 FAIL, 0 TIMEOUT, 0 SKIP.
- queueGate on rerun5 refuses: newest stamp is e0791c9805, which lacks ts3fixes.package.cvl-townie-lost-1229b. Run `node tools/harness/gate-check.ts --branch bugfix/cvl-townie-lost-1229` on the head (result in the lane report), then start rerun5 (not run).

## Lost body: design facts (from child-body-force-1229.md, commit 6d274bd56a, branch child-body-force-1229)
- `SimDescription.Instantiate` in desim-return's make sends `kSimInstantiated`; `DsBuilt` calls `DrBuilt`, which opens the 10 sim-minute window. [verified]
- NRaas Overwatch `InstantationCheck.OnTest` listens to that event, asks `RecoverMissingSimTask.Allowed(desc, true)` and calls `sim.Destroy()` on "not allowed". [verified, read in code]
- We hook that `Allowed`; the window rule was not told whether the Sim has a body, so it refused with one too. The claim is already closed, so the Sim is not made again. [verified]
- Fix: the window refuses only while the Sim has no body (no second body from NRaas).
- Trade: NRaas ErrorTrap's queued CheckRecovery asking after the make is now allowed again and may log "recovered" and reset the Sim (triage oldsave-third-rerun2-1224). [inferred] Unproven: no arm forces it. After rerun5, grep the logs for `recover-return-allowed sim=... by=` with a mod other than `NRaasOverwatch` (the line is capped at 32 per load).
- Not seen in a log yet: the Overwatch destroy itself, and that rerun3 had the same cause. [inferred]
- Rerun5 old-rule arm ends on `visitorclear body` = gone or replaced for Mortimer Goth (watched 120 s); the new-rule arm requires `same`.

## Review findings, 2026-12-29
First review (FAIL at 3239ac71ef). Its text was not saved; this list is read back from the two commits that answered it [inferred].
- The old-rule child arm's logRequire named no Sim, so another NPC's lost body could pass it. Fixed in 37be9c4cfd.
- The return-window trade was not stated, and the code comment cited another lane's doc. Fixed in 06339d9ad0.

Second review (FAIL at 5f5772d2de).
- MAJOR: householdexempt failed (12 unlisted, 4 gone pins). Each site judged: none lost its exemption; sites.json re-pinned, no code or build change. Selftest-all did not show it because the check is classed TIMING and lane mode defers TIMING (the stamp lists it): run `node tools/selftest/householdexempt/run.ts` alone after touching a scope site, as for unloaddesim.
- MINOR: branch of child-body-force-1229.md named above.
- The comment edit in UnloadDesimCore.cs after build commit ab47291220 needs no new package pin: comment lines only, and a package is identified by sha256 and tuning digest; srcDigest is provenance (tools/builds.ts).
- Owed: selftest-all on the new head, lane gate, review, rerun5.

## Return window takes the release rule, 2026-12-30 (supersedes "refuses only while the Sim has no body")
- Now (f605f54c0b, rule of 0386f60a0 on dev/merge/clouding-final-1229): in the window only NRaas Overwatch is allowed for a Sim with a body. ErrorTrap, and a Sim with no body, are refused. Household, selected and unknown scope: unchanged (never refused).
- Reason: a queued ErrorTrap task once reset a returned Sim (Lala Angelista); ab4729122 allowed any asker with a body and reopened that. Agreed with the Lenovo so that rerun5 tests what ships. The "Trade" line under "Lost body: design facts" no longer applies.
- ErrorTrap is NOT tested in the game: no arm makes it ask. Selftest only.
- Log line renamed to theirs: `recover-allowed-return ... has-sim=1 n=N`. Old comparison rule stays on `visitorclear oldwindow` (Overwatch refused with a body).
- Build `ts3fixes.package.cvl-townie-lost-1229c` (sha256 ee37183837a9), rerun5 pinned on it, dry run exit 0 (2 WARN "not checkable" on the recover-line requires). Not run. No gate: review first.
- Review finding fixed: `cvl-townie-1228` now requires the `recover-allowed-return` line for Gunther Goth and forbids the refused one (its `visitorclear make` is the same desim-return make as the child jobs). Queue only.

## Rerun5 triage, 2026-12-30 (bugfix/cvl-make-pick-1230)
- townie + child-oldwindow HOLLOW, one cause: the named Goth home was never clouded (second-pass re-cloud refused it: "a household lives here" / "frozen lot cancelled (guard-E2)"). `visitorclear make townie|child` now picks an NPC whose home is out; queue patterns match any Sim name (the made Sim is bound by put/only-made, not by the regex). Unproven in game.
- cvl-child-1228: different failure, no reply to set_speed after picker_play (19:50:26), make never reached. Cause not known.
- Queue: clouded-visited-lots-1228a-rerun6-20261230, build ts3fixes.package.cvl-make-pick-1230.
