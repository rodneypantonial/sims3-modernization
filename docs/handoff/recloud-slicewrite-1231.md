# Re-cloud sliced write (lane slicewrite-1231)

Base 9fb9bab60b (merge/clouding-join-1231). Follows recloud-slicewrite-1229.md (safety rules there still hold). Nothing
run in game, no build registered. [V] = read in code or tested offline, [I] = inferred.

## State
| Part | State |
|---|---|
| `RecloudWriteSliceCore.cs` driver (from 08eb4a593) | offline tested, no game caller [V] |
| `RecloudWriteSliceRecords.cs`: `IRwsRecords` on `PersistWriter` by reflection, header, tables, statics compare | offline tested on a fake writer, no game caller [V] |
| End-hook branch, switch `kCloudedRecloudWriteSlice` | not brought over (863835c7d has the switch, hook and abort call-ins) |

The change check refuses: a changed field or array entry, a hasher refusal, a group-marshaled record other than
`OwnToken`, a changed, renamed, added or removed named static.

## Piece 4: state
| Item | State |
|---|---|
| 1. One `RecHash` call per slice | done, d939ffef5c: offline test ok, 56 of 56 mutants killed, not compiled against the game references [V] |
| 2. End-hook branch and switch | not started, design below |
| 3. Abort call-ins | not started |
| 4. Compare mode | not started |
| 5. Game compile, repro, queue, test-audit | not started |

### What blocks a straight port of 863835c7d
- Its hook asks native for the end kind (`Mark` op 17) and uses a preset of set+0x19 (bit 4 of OutWrite's `same`).
  This base has neither in `clouded.cpp` [V]; a port needs a native change as well.
- It keeps EA's cycle open from `OutBegin`. In `RcOutIter` the releases (`RhRecloudGate` job detach, `CiOutGate` ids) come
  before `OutBegin` [V]. So a cycle opened there and held over frames breaks "nothing is released before Finish says yes".
- A writer that has started its records cannot fall back to EA's `End`: the object table would hold the positions twice
  [I from the driver]. The fallback needs a writer without written records.

### Proposed way: private writer, no native cycle across frames [I, nothing of it built]
1. In `RcOutIter`, stepped path only, after the ids walk and before the `yield return true` of "F step 5 ends here": make
   our own `PersistWriter` and a private stream, `RcSeed` on it, add the lot's roots in EA's order, `Step` per frame with
   `yield return false`. `RcSeed` takes the writer from the static `mObjectGroupWriter` [V], so ours is in the statics
   only inside a slice (`RwsStatics` Enter / Leave).
2. In the commit step, before the gates: `Unchanged`, statics, object ids. Any doubt drops our writer and the whole path runs as today.
3. After `OutBegin`: put our writer in `mObjectGroupWriter`, keep EA's native writer and task states, then `OutWrite`. In
   the hook, add the task states and `Finish` with the check again, because the gates may have changed records. Success:
   copy the stream into EA's resource, dispose as EA does.
4. `Finish` refuses inside the hook: write whole with EA's own unused writer. It must hold the same seed and the roots
   with the same numbers, because the native lot save has already stored them [I]. If that cannot be shown, the
   hook must fail the write, the lot stays loaded and one whole try follows.

An abort then only drops managed objects, and no native change or op 17 is needed.
**Conflict to settle:** the check of point 3 runs after the releases, as EA's whole write does today. "Nothing released
before Finish says yes" holds only for the check of point 2.

### Read first in the IL (ScriptCore: LoadSaveManager Begin/EndSaveObjects, PersistWriter ctor, End, SaveBaseObject)
- Constructor arguments, stream type, whether `FastStreamWriter` with handle 0 makes a private stream.
- Who adds the roots, and whether the returned number goes into the native object record.
- Where `sTaskStates` is added. If before the record loop, our order differs from EA's and **a byte compare cannot be equal**
  on a lot with running tasks: compare record by record through the references instead.
- Whether a plain field can write a native handle. In a slice such a write must refuse the page: today `Record` catches a
  throw and writes a null record, which is EA's behaviour only when EA's own write would throw too.

### More to refuse
- Objects, households or Sim descriptions made after the seed have no token and would be written whole, so doubled:
  compare the list of references at the seed and in the commit, not only the lot's ids.
- Abort and refusal must call `RcDropTokensIdle`: `RcSeed` fills the shared token maps [V].
- Test hook: call-in places in 863835c7d are CloudedBorn (load, save, travel, born tick poll), CloudedSaveBarrier (before the
  pass), CloudedSliced (load), CloudedRecloud (quit, `RcSliceFlushLot`). Page-in, family switch and Edit Town are only
  polled there; the poll must also run before each slice.
- test/pagewriter-probe-1231 had no commit of its own yet; docs/pagewriter-re-write-1231 (705fb9db10) has a
  handoff on how EA writes a lot page. Not read here.

## First game run must log
records, slices, longest and total slice ms, hash ms when written and at Finish, `RcBuildStatics` ms, commit step ms,
`Marshaled` + `MarshaledType`, `Unreadable`, refusal reason, sliced against whole page compare.

## Risks
- The hash call at the end of a slice is not in the budget check: a slice can run over by its hash time (`HashUs`).
- Lots with other marshaled records never get a sliced page; how many is unknown.
- `SameStatics` covers the statics the page names, not every static field or the content of a static container [V].
- Reflection invoke per record adds cost and garbage [I]; `SaveBaseObject` by reflection is untried in the game's Mono.
