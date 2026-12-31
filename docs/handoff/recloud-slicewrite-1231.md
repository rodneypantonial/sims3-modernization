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

## Piece 4 (next)
- Bring `CloudedRecloudWriteSlice.cs`, the `EndSaveObjects` swap and the abort call-ins from 863835c7d (not its
  `RecHash` copy; the base has it).
- Wire: `new RwsWriterRecords(writer, privateStream, CloudedIc.RecHash, 1) { OwnToken = typeof(RcToken) }`,
  `WriteHeader`, `Begin`, `Step` per frame, task states, then `Finish`.
- `stale`: census ids and generations, plus keep `sRcStatics` from the seed, call `RcBuildStatics` again and
  `SameStatics(seed, sRcStatics, o => kind|type|field|key of the RcToken)`. Any throw means no page.
- Then copy the private stream into EA's resource stream; whole-page write is the fallback.
- A sliced page must equal a whole page of the same frozen lot, byte for byte, before the switch may go on.

## First game run must log
records, slices, longest and total slice ms, hash ms when written and at Finish, `RcBuildStatics` ms, commit step ms,
`Marshaled` + `MarshaledType`, `Unreadable`, refusal reason, sliced against whole page compare.

## Risks
- One `RecHash` call per record in `Step`, each with a new region cache (up to about 1 ms per `VirtualQuery` in a large
  region, measured offline) [I]. If slow: hash the slice's records in one call at the end of the step.
- Lots with other marshaled records never get a sliced page; how many is unknown.
- `SameStatics` covers the statics the page names, not every static field or the content of a static container [V].
- Reflection invoke per record adds cost and garbage [I]; `SaveBaseObject` by reflection is untried in the game's Mono.
