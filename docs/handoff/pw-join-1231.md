# Page writer join: hand-off (merge/pagewriter-join-1231)

## Done
- Merge 1 of 3: feature/pw-wp5-adapter-1231 @ 3f272abbb5. Four conflicts, both sides kept.
- One 3f272abbb5 test expectation changed: a take stopped by a page-in now answers "pause" at the next Begin
  (join's finding 5: every stop but save, quit and load waits).
- pagewriter/run.ts ok, adapter.ts ok with 50/50 mutants (two anchors moved from mSnap to s), pwcheck 290/290
  (mutants not run).
- NOT done: recloud and frozenpageout runs (stopped), ts3fixes/ts3agent compile, push.

## Left
1. Merge dev feature/pw-slice-0101 @ 42b0ff65b3 (handoff docs/handoff/pw-slice-0101.md). Keep this merge's kStates source.
2. Merge 2848a6aca5 (on dev/bugfix/pw-format3-0101). Not fc8c39cfbd unless asked.
3. a: recloud/run "docs/399 S2 off path" yield count on the slice branch.
4. b: answered yes by reading, not fixed. The own-page path (CloudedRecloud.cs about 1950-1970) returns before EA's
   "ids walk stale" check (about 1990). Gates runs RcStale (census, swGen) only; nothing compares CiSimStamp() with
   ci.Sims, and our take spans many frames. CiLate re-walks only household/unknown and instantiated Sims, so a new
   offline description can go unwalked. Fix: helper RcIdsStale(id, ci, genNow) wrapping RecloudCore.WalkStale + RcStaleLog,
   used by EA's path and first in pl.Release (before RhRecloudGate, which detaches jobs). Add a source wire and a
   mutant (adapter.ts `wires`, or recloud/run.ts).
5. c: PwCheckCore.HasKid is not in this tree yet (comes with the slice). SameChild compares Place for kept children only.
6. d: silent-drop scan of both sides' added lines, conflict markers.
7. Checks: recloud, recloudtrigger, recloudwriteslice, pagewriter, adapter, pwcheck, frozenpageout, householdexempt with
   mutants; compile against assemblies and assemblies-ea169. Logs C:\ts3wt\_selftest-logs\pwjoin2-.
8. Push to dev after the merges compile, again after the checks.

## Round 3 (pwjoin3)
- All three merges in and pushed to dev; ts3fixes and ts3agent compile against assemblies and assemblies-ea169.
- Outdated id list fixed (RcIdsStale, first in pl.Release). HasKid needs no stack key (comment at HasKid).
- recloud "7 yields": the 7th is `while (PwStep()) yield return true;`, inside `if (stepped && why == null)`.
- OPEN: recloudwriteslice fails one check, GameTest.cs "port: sealed, statics unknown": RecSeal(9) answers "changed"
  (expected null), RecStale(9) "unknown". Cause not read, and not checked whether 3f272abbb5 already failed it.
  Its mutants have not run. run.ts now prints why the unmutated run fails.

## Round 4 (pwjoin4)
- recloudwriteslice is green (803ec2da2f); mutants 191 killed, 0 not proven, 0 survived. The OPEN item above is closed.
  Cause: the fake PersistWriter in GameTest.cs made no class entry, so the fake hasher (format 3 refused since
  2848a6aca5) could not hash the seeded record. First failing commit: 1e09f60c46; 3f272abbb5, b8ce77a121 and
  afcfc3d9f5 pass. No product change. "statics unknown" there means the named statics (RecStale), not EA's save statics.
- NOT started: merge of feature/pw-natbodies-0101 @ 2b37c313ad, its compiles and suites. `git merge-tree` shows
  conflicts in native/ts3native/clouded-pw-ea.inl, tools/selftest-all.ts, tools/selftest/pagewriter/PwAdapterTest.cs
  and tools/selftest/pagewriter/adapter.ts.

## Round 5 (pwjoin5): natbodies merged (cfce53549a)
- Internal-call version is 25 (`CL_IC_VERSION`, `PwNat.kIc`). With an older native, ts3fixes refuses with
  `native-writer-old-ic-need-25`, and the `pw-own switch` log line shows `ic=` and `need=`. There is no reservation kind
  for this number; the comment above `CL_IC_VERSION` in clouded.cpp records it. An older ts3fixes cannot be told
  apart by the new native, but its `PwNat.Ready` is false.

## What still stops the writer from running in game, in order
1. `PwNat.Ready` and `PwPackNat.Ready` are false: CloudedPwNat.cs:10 and :28. Set last.
2. WP0 game probe: does the record call work outside the save pass (pw-wp1-1231.md:38). `g_pwOps` has no offline test;
   the first proof is a byte compare in the game.
3. `kSealCounted` false (CloudedPwAdapter.cs:85): measure the native object count in the game first (offline gave 0 for
   an empty root list and 3 for 3 tokens, not 1).
4. Shadow compare unwired (round 6 did not start it): `Compare` answers Unknown (CloudedPwAdapter.cs:171), `PwPlay.Begin`
   passes false (CloudedPwAdapterCore.cs:348). See "Round 6" for what it needs.
5. Per-type keep list: done in round 6. `QuietReady` (2000 takes, CloudedPwTake.cs) still has no caller.
6. Lots with kept or omitted objects are refused: clouded-pw-row.inl:20-21, and partial or hull lots `partial-lot`
   (CloudedRecloud.cs:1961, :1964).
7. Door ids: never run in game; retail 1.67 answers unknown (refused). That `+0x8D` means "edit under way" is inferred.

### Test fixes in round 5
- recloudwriteslice: stand-ins for what `NatHand` calls (the port extract did not compile after the merge).
- recloudtrigger: two source checks followed the `RcIdsStale` helper; both already failed in the round 3 log (pwjoin3).

## Round 6 (pwjoin6): per-type keep list
- `node tools/pw-keeplist.ts` writes CloudedPwKeepList.cs from the two tables (`--check` compares). ea169 1907 of 1931
  types, steam167 1830 of 1836. A type is in only when every state of it is `equal`.
- Type only, not type and state: a state is one branch of one field as tools/pw-coverage.ts reads it from page bytes. The
  game code has no such key and would need that reader restated over live objects.
- The gate is in PwAdapterCore's Seal step: `type-unproven <name>` before RecSeal. Edition comes from native Mark op 27
  (no IC version bump: an older native does not answer the magic value, so no list).
- Cost of the gate: the refusal comes after the take read the whole lot. An earlier check would save that work.
- Unchecked: that runtime type names match the tables' page class names for arrays, delegates and Type objects. A mismatch
  only refuses (EA's page). One array entry of the EA table never matches.

## Left: shadow compare (step 1), none of it built
- A shadow take must skip the type gate, or no new type can ever be compared.
- A driver that begins `Run.Begin(lot, true)`, runs EA's cloud path at `PwPhase.EaWrite` and then calls `Run.EaDone`.
  PwAdapterCore.After only does that for `OutOfPlay`.
- `Compare`: a native worker job that reads EA's page and ours, matches tokens and compares record by record. The offline
  rules exist in TypeScript only (tools/pw-page-compare.ts); Animation and VisualState bytes change on a frozen lot
  (pw-wp4-1231.md), so they need their own rule, not a byte compare.
- Our temp page: a name EA's writer cannot collide with, deleted by PwPackCancel on cancel, save, travel and quit (test it).
- Sidecar file (never in a save): removed types, written on a difference; a broken file means no list. Add PwKeep.Remove
  with it. PwCounts.Shadow still counts by lot totals, not by type.


## Round 7 (pwjoin7): first part of the shadow compare
- Done: `PwKeep.Name` spells an array `[]<Element>` (as tools/save-objs.ts reads a class table). Delegate names matched
  already. `PwPlay.Begin(lot, true)` passes the type gate (`PwAdapter.Shadow`). Nothing in the game calls it.
- Name check limits: neither table lists a System.Type class, and no array type is `equal` (the one array row is labelled
  `array of []<...>` and not compared). Unchecked: whether a take's record list ever holds an array or a Type object
  (MonoType). If it does, the gate refuses the lot whatever the spelling.
- Not built: the switch, the driver, the compare, the sidecar, temp cleanup.

### Design notes for the rest (from reading, nothing run)
- DANGER: our pack job names the page by lot and generation (PwPackMeta, clouded-pw-pack.inl), the same name EA's write
  may take. A shadow take needs its own name (suffix), must write no .hdr, and PwPackRow must refuse it. Otherwise
  PwPackCancel after EA's write can delete EA's page.
- EA's writer calls PwNatForget, which drops our session at stage >= 2: run it only after PackPoll answered done.
- Driver: RcOutIter's own-page branch is `PwOn()` only. Shadow: run the take to PwPhase.EaWrite, fall through to EA's
  path, call `Run.EaDone` in a finally. `PwPlay.After` answers EaWrite with OutOfPlay, so it needs a shadow branch.
  Ready(): give shadow its own condition; `kSealCounted` also blocks `NatSeal` through `Trapped`.
- File IO (both pages, sidecar) has to be native (no System.IO in the game): a clouded worker job, with new icalls.
- Compare: the field parser exists only in TypeScript. A native byte compare by record number can call a record equal only
  when class table, key table and record count match; anything it cannot follow must answer unknown, not "different".

## Round 8 (pwjoin8): shadow run in game, design only (context limit reached; no code changed, nothing built or run)

Task: a shadow run only writes files (EA's page is used; ours is unused). The comparison is offline
(tools/selftest/pwbytes/page.ts, worktree pw-offline-0101). This replaces the in-game compare, the sidecar and the
field parser of rounds 6 and 7.

Points, none built: 1 safe shadow name, 2 switch, 3 driver, 4 pairing and limits, 5 step time, 6 log line.

### Driver order: EA first, then ours (from reading; not run)
- Place: RcOutIter (CloudedRecloud.cs), after `OutWrite` answered 0 and before `RcDropRecord`. The row is in and the
  objects still stand; nothing yields there.
- Run the whole take in that one sim step: loop `PwPlay.Step` until `PwPhase.EaWrite`, then `Run.EaDone`. No sim step,
  page-in or save can come between, so the lot cannot change. Across several steps this order is NOT safe: the row is
  published, so a page-in or save would meet a lot that is out and still standing.
- Catch everything: from the row on, a throw books the lot through RcDropThrew.
- `LiveMs` does not move inside one step, so kTakeMs never fires: the loop needs its own CbNowUs bound, then Abort.
- Use a PwPort and PwPlay of its own, so normal pauses and counts stay untouched.
- In shadow `pl.Gates` must return null: a refusal at Check closes the job, which deletes the page.
- Skip partial and hull lots (the `part` test of the own-page branch).
- `Release` is not run. EA's path has already released the catalogue ids, so our take reads the state EA wrote.
- Unchecked: whether `PwRecGame.EaQueued` is 0 right after EA's write (else Seal answers `ea-writer-used`); whether a
  second script save cycle on the same objects has side effects (PreSave runs again).

### Names and native safety (point 1)
- Arm shadow with a new Mark op 28 (one-shot, consumed by PwNatOpen; returns a magic value, so an older native reads as
  not ready; no new icall, no CL_IC_VERSION change, as op 27).
- TWO shared names, not one: PwPackMeta (clouded-pw-pack.inl) builds `page.<lot>.<gen>.pkg`, and PwEaPkg
  (clouded-pw-ea.inl) builds `...pkg.temp` and deletes it on open, close and discard. ClOutBegin uses the same temp name.
  Shadow needs its own folder and name for both, e.g. `pair.<lot>.<gen>.<edition>.own.pwpage` and `.ea.pwpage`
  (neither `page.*` nor `.pkg`), outside Saves and outside ClDir.
- gen = the gen of EA's row (g_clSet). No row: refuse the open.
- Shadow pack job: write only the package (no .ids, no .hdr), then copy EA's page (`ClDir\page.<lot>.<gen>.pkg`) on the
  worker, CopyFileW with fail-if-exists through a .tmp. A failed copy deletes our page too.
- On success set `made = 0`: the take ends through Compare (answers Unknown) and then PackCancel, which must delete
  nothing. PwPackRow must refuse a shadow slot.
- Test in the pw pack selftest: cancel, fail, abort and forget in shadow leave EA's page and temp byte for byte;
  mutant: shadow keeps the EA name.

### Switch, limits, log (points 2, 4, 5, 6)
- `cloudedownpageshadow`: Tunable kCloudedOwnPageShadow=false (Instantiator.cs), a case beside `cloudedownpage` in
  Fixes.cs SwDefault, one `pw-shadow switch ...` read-back line. Ignore it while cloudedownpage is on.
- Its Ready cannot use PwNat.Ready / PwPackNat.Ready (both false): check ic >= 25 and the op 28 answer.
- kSealCounted (CloudedPwAdapter.cs NatSeal through Trapped): pass true only for the shadow port.
- Max pairs: a Tunable, handed to native with the arm; native counts pairs, checks the 25 GB floor with
  GetDiskFreeSpaceExW, deletes no old pair, logs the stop.
- Output folder: not yet chosen. Find where the native log and dumps go (not looked up).

## Round 9 (pwjoin9): shadow native built, the call sequence for the managed driver
All in one sim step, after `OutWrite` answered 0 and before `RcDropRecord`. Not run in game.
1. Ready: ic >= 25 and `Mark(28, 0, 0, count=0, ...)` == 0x50575348 (also disarms). Any other answer: older native.
2. Arm: `Mark(28, 0, 0, count=maxPairs, ...)` == 0x50575348. Arm only right before Open: the next `PwNatOpen` uses it up.
3. `PwOpen(lo, hi)`: 0 = open. -29 = no EA row or gen, -30 = pair limit or under 25 GB free, else as a normal take.
   -1 (not live, not the sim thread) did not reach native open: disarm with count=0.
4. Start, Slice, Hand, Seal until 0, Post, Poll: as a normal take. `pl.Gates` null.
5. Poll: 1 = the pair is on disk (`bytes` = our package), 0 = pending (own time bound), below 0 = failed, no pair.
6. Never `Row` (answers 0). Always `Cancel(take)` at the end: after success it deletes nothing. Before Hand, or on a throw or
   time-out, `Abort()` and then `Cancel(take)`.
Files: `<folder of ts3native.log>\pwpairs\pair.<lot>.<gen>.<steam167|ea169|retail167>.{own,ea}.pwpage`.
Log: `clouded: pwnat pair lot= gen= own= ea= result=ok|cancelled|failed rc= error=` (one per posted take),
`clouded: pwnat pair stop: pairs= max= free_mb=` (once). A refusal before Post logs no pair line.
EA 1.69 native build at 3758f813 passed, `selftest pwpack ok` with the shadow tests. Not run: Steam, retail (`pwjoin9-native-*.log`),
the new `// mutant:` lines, pagewriter `--mutate`, pwnatbodies. pwnative
passed (0 failed) once; a second run failed at line 342 (a test file write) while the EA build ran: rerun.

## Round 10 (pwjoin10): managed switch and driver of the shadow run. Not run in game.
- `cloudedownpageshadow` (kCloudedOwnPageShadow=false; ignored while cloudedownpage is on), kCloudedOwnPageShadowPairs=200.
- Driver: `PwShadow` (CloudedPwAdapterCore.cs), called from RcOutIter before RcDropRecord. In the step: take to EaWrite,
  then EaDone. The pack answer is collected by `PwShadow.Tick` (the shadow take's PackCancel / NatClose wait for it).
  20 s bound on the steps, and again on the wait. A lot that arrives while a job pends logs `result=busy`.
- Log: `pw-shadow switch cloudedownpageshadow= cloudedownpage= native= ic= need= pairs=`,
  `pw-shadow lot= gen=- result= records= objects= refused= longest= total=`, `pw-shadow types lot= <names>`.
  gen is `-`: no managed reader of the row's gen; join with `clouded: pwnat pair lot= gen=`.
- Built: ts3fixes and ts3agent, 1.67 and 1.69; adapter suite plain ok 371. Not run: `--mutate`, native builds.
- Unproven: EaQueued 0 right after EA's write (else `result=ea-writer-used`); effect of a second PreSave on the objects;
  step length of a whole take in one sim step; records closed and EA's writer of a later lot run while the job pends.

## Round 11 (pwjoin12): review findings. Stopped at the context limit. NOTHING BUILT OR TESTED.

Edited, unbuilt:
- F1 `PwNatOpenNow()` (clouded-pw-ea.inl) is false for a posted shadow job. Read of the callers: PwNatOpen stays busy (stage 3),
  so g_pwEa is not overwritten; PwIcStart/Slice/Hand now refuse; Poll does not use PwNatOpenNow. A page-in or save still
  cancels the pending job (PwNatAbort): the pair is lost, nothing is overwritten.
- F2 PwShadowOn: guarded, false on a throw (ResetException passes), no native call with the switch off (the switch line is
  now only logged with it on). RcOutIter calls it inside the try/finally.
- F3 the reset path calls RcDropDue after RcDropRecord.
- Found beside the RcSeed question: PwRecGame.Free ran RcDropTokensIdle in the shadow run, before the lot is booked; with no
  other lot out it drops the token maps RcDropRecord's later steps and the page-in read (inferred). Now skipped in shadow.

Left:
- F1 native test (shadow posted, ClOutBegin of another lot accepted, both end) and its mutant line. No test drives
  ClOutBeginImpl to 0 yet: clouded-offload-test.h:598 has the nearest fake world.
- F4 PwPairCopy (clouded-pw-pack.inl): replace CopyFileW with a read through a FILE_SHARE_READ|WRITE|DELETE handle and own
  write of the .tmp; drop the pair when size or CRC differ from EA's row (g_clSet: see ClPageCheck for the CRC in the .hdr).
  The selftest "failed copy" case (share 0 handle) then needs PW_E_OPEN/PW_E_READ instead of PW_E_WRITE.
- F5 session stamp in PwPairName: pair.<lot>.<gen>.<session>.<edition>.own|ea.pwpage; adapt
  tools/selftest/pwbytes/pairs.ts in worktree pw-offline-0101 (not looked at).
- RcSeed second run, NOT settled. It replaces sRcStatics / sRcStaticsUnread / the seed timers, calls TkpSeedLot again, calls
  RwpSeedBegin, and moves the page objects' tokens to sRcTokPruned (idempotent for the same page set, inferred). NamedStatics
  saves and restores sRcStatics for its build; Seed does not. Read RcTokenFor, RwpSeedBegin, TokenPrune SeedLot and RwpReport.
- ts3fixes 1.67 and 1.69, adapter suite, EA 1.69 native build (selftest pwpack).

## Round 12 (pwjoin13): F1, F4, F5 done, the round 11 compile error fixed. Not run in game.
- F1: native test `TpwShadowBeside`, mutant lines at `PwNatOpenNow`. It proves the one-session gate only (-2, no world):
  EA's lot writer itself needs game code and is not driven.
- F4: `PwPairCopy` reads with full sharing and checks length and CRC against the .hdr EA's row names (`PW_E_DIFF`);
  a held page is `PW_E_OPEN`.
- F5: `pair.<lot>.<gen>.<session>.<edition>.own|ea.pwpage`, session = seconds since 1601 at the first pair of the process.
  The offline reader (feature/pw-offline-0101, d40dcac4ba) takes that name.
- acc26c9569 did not compile (lost `#endif` in CloudedRecloud.cs): fixed.
- Logs `C:\ts3wt\_selftest-logs\pwjoin13-*`. Not run: `--mutate`, Steam and retail native. RcSeed second run: still open.

## Smoke queues for the shadow run (not run)
- `tools/harness/queues/pw-shadow-smoke-0101-{ea,steam}.json`, repro `pw-shadow-sv`. EA 1.69 first.
- Before the run: mutation test done, build and register the set, replace `<build>` in the pins.
- Audit: exit 0, one time-limit proposal (timeoutMin 35, all allowed waits 71 min). Dry-run `--no-preflight`: exit 0, pins missing.
- Unverified: the 12 lot ids page out without the far-sim switches (at least 5 of 13 with the venue lot must).

## Round 16: test gaps and queue edits (stopped at the context limit)

Done: adapter shadow-throw and seal-once mutants (70 of 70, C:\ts3wt\_selftest-logs\pwjoin16-adapter-mutate.log), port of 3fbc5be5d4, repro pw-shadow-sv, both pw-shadow smoke queues.

Open:
- Checks not run after these edits: ts3fixes and ts3agent 1.67 and 1.69, recloudtrigger, recloud, test-audit.ts, queue dry-run of both files.
- pwnative harness does not compile: clouded-pw-pack.inl 320-321 needs g_clSet, g_clSetN, ClFind. Add a test-settable row to tools/selftest/pwnative/pwnative-test.cpp (cover the shadow open with and without a row), then plain, then --mutate (timeout 3600, log pwjoin16-pwnative-mutate.log).
- pwnatbodies harness does not compile: tools/selftest/pwnatbodies/pwrow-test.cpp needs PwMeta::ea, g_pwEa.eaPage and PwPairDir (clouded-pw-row.inl line 11). Fakes are at lines 11 and 15.
- 6625b5c19d not taken: it conflicts, the born second pass requeue it extends (from df1aa7102c on) is not in this branch.
- PwShadow.Tick also swallows a ResetException (its catch has no pass-through). Not changed.

## Round 17: harness repair and checks (stopped at the context limit)

Harness fixes (tools/selftest only): pwnative has g_clSet/g_clSetN, the real ClFind and a ShadowRow test (row, no row,
other lot, other generation). pwrow cuts the real PwMeta from clouded-pw-pack.inl and checks the shadow branch.
pwnatbodies switch check: outdated (868e5ca054 added the shadow makers), now counts 5 makers and checks the shadow gate.

Exit 0: pwnative plain, pwnatbodies plain, ts3fixes and ts3agent 1.67 and 1.69, recloud (262 of 262), recloudtrigger,
recloudwriteslice, pagewriter adapter (385), pwcheck, cloudednativeguard, test-audit, retail native build of the branch.
Steam native log pwjoin15-native-steam.log ends "built out\ts3native.asi". Queue dry-run of both pw-shadow smoke files:
exit 2, only the four missing build pins.

Open:
- pwnative --mutate: run 2 later passed, 108/108 killed, none survived. First run stopped on the unmutated base, "2 failed" (test lines 344 and 428, a temp file write
  failed; plain had passed with 0 failed, so flaky, cause inferred). Log of run 2:
  C:\ts3wt\_selftest-logs\pwjoin17-pwnative-mutate2.log. The mutants are written to build/ only, the sources stay clean.
- The same flake during a mutant would count that mutant as killed (inferred).
- pwnatbodies --mutate was not run (new mutants: shadow row branch, two shadow gate swaps).
