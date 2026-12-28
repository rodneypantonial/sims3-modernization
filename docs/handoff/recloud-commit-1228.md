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

## Not done: step 2 (byte stamp), no code written
Design as worked out, to build next:
1. Native: copy `native/ts3native/clouded-writehash.inl` whole from recloud-freeze-r3-1228; add `ClRwhGcRoom` +
   `ClIcRecHash` (r3 clouded.cpp ~4114-4150) before the clouded-journal.inl include, register
   `Ts3Fixes.CloudedNative::RecHash`, CL_IC_VERSION 21 -> 22, stub `CL_STUB(RecHash, -1)`, extern + wrapper in
   CloudedBorn.cs (r3 lines 76, 162). fmt array all zero, threads=1.
2. Switches `cloudedrecloudstampshadow`, `cloudedrecloudstampdecide`, both false (Instantiator.cs next to
   kCloudedRecloudIdsSlice, Fixes.cs name case, tools/harness/fix-repro-check.ts entry).
3. CiWalk (CloudedIdentity.cs:520): with either switch, seed household / player descriptions first; keep every
   dequeued entry {o,depth,via,player}; hash the depth<4 ones at the END of each Step (no sim runs inside a step).
4. At the commit (CiOutGate): doubt (walk again as today) when a hash status != 0, the count differs, or a
   description's CiPlayer differs from its seed. Else walk again from changed entries with the SAME seen set.
5. In that re-walk only, CiStep's `seen.ContainsKey(v)` return (CloudedIdentity.cs ~645) must not return when the
   new path is shallower or newly player (record depth/player per object and compare): expand it again.
6. Pure part in RecloudCore (changed indices or null; the shallower/player test) with tests + mutants in
   tools/selftest/recloud: changed node found, new reference found, unchanged passes, unreadable node refused.
7. Shadow: run the stamp first, restore w.Hits / w.Refuse, then the old late walk decides. Log
   `recloud-stamp: lot= result=ok|doubt:<why> nodes= changed= stamp-ms= record-ms= walk-ms= missed= extra=`.
   missed = old hit or refusal the stamp did not give. extra is expected (offline NPC descriptions).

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
1. Script build (ts3fixes) and selftests: recloud, recloudtrigger, modguard, frozenpageout, saveaudit, then
   `node tools/selftest-all.ts`.
2. Mutants at the fold (two anchors changed: modguard M line, frozenpageout Global release).
3. Queue: not written. To write: smoke, then control vs shadow arm with the frame-time lines
   (tools and method: docs/handoff/recloud-freeze-r4.md on branch recloud-freeze-r3-1228), require one
   `recloud-commit:` line per commit and the lap sum within 10 ms of max-step-us.

## Risks
- `recloud-commit` adds up to 20 small string concats to the commit step.
- A commit that ends before the drop leaves no lap line: the refusal path is untimed.
- The dirty-why line of an unstepped one-step op prints at its stage=done.
