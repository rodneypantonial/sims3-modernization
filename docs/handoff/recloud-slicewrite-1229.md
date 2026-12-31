# Re-cloud sliced write (lane slicewrite-1229)

Base 276a1d110. Nothing run in game. [V] = read in code or a measured log, [I] = inferred.

## What the r3 branch has (863835c7d, docs/12390 there; none of it in this base)
| Part | State |
|---|---|
| `RecloudWriteSliceCore.cs`: record-loop driver, abort reasons, statics parking | compiles, offline test, not connected [V] |
| `CloudedRecloudWriteSlice.cs`, `EndSaveObjects` swap, abort call-ins, native preset of set+0x19 | switch `kCloudedRecloudWriteSlice` off, compiled, never run; drives no records [V doc] |
| `clouded-writehash.inl` + icall `RecHash`, log-only hash switch, queue `recloud-write-hash-1228-ea` | native test, never run in game [V doc] |
| Change check, game adapter of `IRwsRecords`, end-hook branch | missing [V] |

Needs from the release code: the sliced walk and `Recheck`, `RcSeed` tokens, frozen page-out, save/load/travel call-ins [V].

## What can be cut
EA's native write (0xC6E890, one pass, no resume point, no re-entry guard, docs/399 18.2 [V]) stays one call. Only the
managed `PersistWriter.End` inside it can be written beforehand, in our own stream, between two records [V doc, IL].

| Way | Gain on the 278-object lot | Risk | Buildable now |
|---|---|---|---|
| A. slice the managed End | script part, about 52-58% of the write: about 120 ms of 223 [I, share from small lots] | silent mixed page if a change is missed; needs freeze + change check | yes, the check |
| B. take seed and gates out of the step | seed collection about 50 ms of 120; gates unknown part of 244 | seed: a missed new object is written whole (double); finding it costs the walk again (docs/399 18.3 F1). Gates must answer last | no: which gate costs is not measured |

**Picked: A**, because its next piece needs no run and B's does. On gain per risk B's gates may well be better: read the
`recloud-commit:` laps first (RUN FIRST, queue `recloud-stamp-1228-ea`, older pins) and move whatever dominates.

## A: slices and safety
- Slices: freeze, seed, records at 8 ms per frame (about 15 frames for 120 ms [I]), then one commit step.
- Between two slices anything may change. Detected by: census ids and generations (objects made or destroyed), a hash of
  every written record taken when written and again at Finish (fields and arrays), the statics compare (not built).
  Any difference or any record that cannot be hashed: no page.
- Save, load, travel, arrival, lot entry, quit: abort. Nothing is released, detached or given a row before Finish says
  yes, so the lot stays in and complete, no object is lost or doubled, and nobody waits.
- Not covered by a hash [I]: static field blocks, task stacks (written at Finish), native objects (entry list at Finish).

## Expected longest step
Still the commit: about 0.7 s minus about 120 ms plus the second hash (20-60 ms [I]), so about 0.6 s on 278 objects.
**50 ms is not reachable by A alone**: native object loop 36-82 ms and stream close 37-50 ms stay [V small lots], seed,
gates and detach too.

## Next pieces, in order
1. Built here: driver + record change check (`IRwsRecords.Hashes`, offline test, red without the check).
   Its switch `kCloudedRecloudWriteSlice` (off) comes with step 4; until then nothing calls this code.
2. RUN FIRST: `recloud-write-hash-1228-ea` (record count, bytes, hash ms) and the stamp queue (laps).
3. Game adapter of `IRwsRecords` (reflection on `PersistWriter`, `RecHash` icall), statics compare.
4. Connect: end-hook branch, switch `kCloudedRecloudWriteSlice` (off), sliced page compared with a whole page.
5. Move the dominant gate; seed and detach in their own steps.

## Static review
No game code calls `RwsDriver`: the build behaves as before. The check only refuses; it never turns a refusal into a page.

## Pre-mortem
A record the native hash reads incompletely hides a change (I-12390-9; compare byte counts in the log run). An
adapter that returns a constant passes every check: the game test must change a field between slices and see no page.
Re-hash too slow on a large lot: A then moves the stall instead of removing it.
