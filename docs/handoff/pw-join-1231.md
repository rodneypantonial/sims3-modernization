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
4. Shadow compare unwired: `Compare` answers Unknown (CloudedPwAdapter.cs:171), no caller begins a shadow take
   (CloudedPwAdapter.cs:198, CloudedPwAdapterCore.cs:348 passes false).
5. Keep list: `KeepReady` is one total of 500 takes / 150 lots and `QuietReady` 2000 (CloudedPwTake.cs:690-691), and
   neither has a caller in the adapter. Replace by a per-type list built from the compare tables.
6. Lots with kept or omitted objects are refused: clouded-pw-row.inl:20-21, and partial or hull lots `partial-lot`
   (CloudedRecloud.cs:1961, :1964).
7. Door ids: never run in game; retail 1.67 answers unknown (refused). That `+0x8D` means "edit under way" is inferred.

### Test fixes in round 5
- recloudwriteslice: stand-ins for what `NatHand` calls (the port extract did not compile after the merge).
- recloudtrigger: two source checks followed the `RcIdsStale` helper; both already failed in the round 3 log (pwjoin3).
