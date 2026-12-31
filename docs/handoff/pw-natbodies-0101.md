# Page writer native bodies, handoff (2027-01-01)

Branch `feature/pw-natbodies-0101`: `feature/pw-wp5-adapter-1231` @ 3f272abbb5 + `feature/pw-wp1-1231` @ ca244dda14. Not run in game. ic version 24.

| Function | Caller | Contract (unknown means) | Native data | State |
|---|---|---|---|---|
| `PwNat.TaskCtx(ids)` | adapter World and Scripts | below 0: counted as a script | host global 0x11D4BBC (rows both editions) | built |
| `PwNat.Open(id)` | NatOpen | refuses, lot stays | `PwNatOpen` rows (retail 1.67: 0, answers -10) | built |
| `PwNat.Start(ids)` | NatStart, after the seed | 0 = started, else ended | `PwNatStart`, `g_pwOps` | built |
| `PwNat.Slice(us)` | NatSlice | 1 more, 0 done, below 0 ended | `PwNatStep` | built |
| `PwNat.Abort()` | NatClose, FreeBuffers | none | `PwNatDrop` | built |
| `PwNat.Seal()` | NatSeal | not 0: thrown away | `PwNatSeal` exists | NOT built: contract mismatch |
| `PwNat.Ready()` | Ready, PwOn log | false: no take | none | constant false |
| `PwPackNat.Ready/Post/Row` | adapter | false: refused | `clouded-pw-pack.inl` | NOT built: contract mismatch |
| `PwPackNat.Poll/Cancel` | adapter | below 0 failed | `PwPackPoll`, `PwPackCancel` | not built: unreachable without Post |
| `PwDoorsNat.Take(lot, into)` | Doors | below 0 unknown | `ClDoorsTake`, only on `feature/save-pagefree-1231` | NOT built: EA 1.69 record layout unread |

## What is missing
- Seal: native `PwNatSeal` answers 1 over several slices, needs `PwPackMeta` for the take first and posts the pack job itself (`PwSealPost`).
  The adapter calls Seal once, then `PwPackNat.Post(take, lot, doors)`. Decide who posts, who passes meta and doors, then add the icalls.
- Row: needs the `ClLot` row plus the publish lines of `OutWrite`.
- Doors (static RE): read the EA 1.69 record writer 0x663AE0 body: first 16 bytes are the two door ids, and +0x10 marks version 3 (docs/1060 §11.19: inferred).
  Table, lock and node offsets are verified there.
- Besides these: `kSealCounted` false, `PW_PACK_BUILT` as merged, `PwLot.Slice` (drop record) unfilled, shadow compare unwired, WP0 game probe of the record call.

## Tests
`tools/selftest/pwnatbodies/run.ts [--mutate]`: icalls over fakes, plus a source check that switch 0 reaches no new icall.
TaskCtx itself (missing address, faults, mutants) is in `pwnative`.
