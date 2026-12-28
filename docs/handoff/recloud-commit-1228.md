# Re-cloud commit step (branch feature/recloud-commit-1228)

Base: merge/clouding-release-1228 at 856b203a5. Nothing compiled, selftested or run in game.
Design: lane note recloud-commit-stall-1228 (reading only).

## Done: step 1
- `recloud-commit: lot=... ms census= stale= npchold= walkstale= globalrelease= festival= owner= task= rhgate=
  idsrelease= acrunning= layout= nativeonly= fx= same= fingerprint= begin= seed= nativewrite= record= detach=`
  (`RcLap`, CloudedRecloud.cs). One line per commit that reaches the drop; a refused or failed commit prints none.
- `RcStale` returns its `RcGen`; `WalkStale` reuses it (0 = not read, then it reads).
- `MgDirtyWhy` is now `MgDirtyLater` (copies inputs) + `MgDirtyFlush` (next RcStepBegin / RcStageDone).
- Labels: a `recloud stage=X` line is printed when X STARTS. stage=seed to stage=write is the seed,
  stage=write to stage=detach is EA's native write. Stage names unchanged (queues match them).

## Written: step 2 (byte stamp), not compiled or run
- Pure rules: `RecloudCore.StampChanged / StampSeedDoubt / StampExpand`, tests and mutants in tools/selftest/recloud.
- Glue: `CiWalk` (records, `Again`), `CiLate` in CloudedIdentity.cs; `RecHash` icall (CL_IC_VERSION 22).
- `cloudedrecloudstampshadow` (off): the old walk decides; `recloud-stamp:` line per commit.
- `cloudedrecloudstampdecide` (off): the stamp decides. Doubt and the 1st, 9th, 17th ... decided commit run the old walk.
  A miss seen in such a check or in shadow turns the stamp off for the session. With shadow on, the old walk decides.
- A miss is only seen on commits that run the old walk: between checks, decide trusts the stamp.
- The stamp needs the sliced walk (`cloudedrecloudidsslice`, on).
- Queue tools/harness/queues/recloud-stamp-1228-ea.json: smoke, shadow, control. Not started.

### What could fool the hash
- GC moves nothing (Boehm) [inferred from docs/12390]; the kept list holds the objects, so no address reuse.
- Struct fields are walked as boxed copies; the copy never changes, the holder's inline bytes do (covered).
- Array mutation: the hash follows arrays from the object, and arrays are nodes themselves.
- Below depth 4, leaf-only fields, statics, native references: the walk is equally blind today.
- A hit test can change with no byte change (object moves onto the lot): the census SameIds check covers lot
  objects; player status of a description is compared (point 4).
- A player path reaching an object first claimed by an NPC root is pruned by today's first walk; today's late
  walk (fresh seen) can still catch it, the stamp cannot unless seeds go player first (point 3).
- 64-bit FNV collision: ignored.

## Build and test list
1. Native: build ts3native for EA (/DTS3A_TABLE) and Steam, native selftest. Cherry-pick 93d6e4cdb (stage-frame line,
   tools/harness/recloud-frames.ts, branch recloud-freeze-r3-1228) first; without it there are no frame numbers.
   Bump the version string in ts3native.cpp. Register `ts3native.asi.rst1228-ea169`.
2. Script: build ts3fixes twice, `rst1228-ea169` (defaults) and `rsts1228-ea169` (kCloudedRecloudStampShadow on); register.
3. Selftests: recloud, recloudtrigger, cloudedidentity, modguard, frozenpageout, saveaudit, then `node tools/selftest-all.ts`.
4. Queue dry-run, then smoke. Shadow and control are timing jobs: quiet machine.
5. Mutants at the fold (anchors changed earlier: modguard M line, frozenpageout Global release; new: 9 stamp mutants).

## Risks
- `recloud-commit` adds up to 20 small string concats to the commit step.
- A commit that ends before the drop leaves no lap line: the refusal path is untimed.
- The dirty-why line of an unstepped one-step op prints at its stage=done.
- RecHash hashes 4..16 MB per lot on the calling thread, twice (record + commit): cost not measured.
- A first-walk hit or refusal is kept as is; a chain slot reached again by a shallower path costs one depth level in the re-walk.
