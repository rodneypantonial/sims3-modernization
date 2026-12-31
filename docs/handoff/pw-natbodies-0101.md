# Page writer native bodies, handoff (2027-01-01)

Branch `feature/pw-natbodies-0101`: `feature/pw-wp5-adapter-1231` @ 3f272abbb5 + `feature/pw-wp1-1231` @ ca244dda14. Not run in game. ic version 24.

| Function | Caller | Contract (unknown means) | Native data | State |
|---|---|---|---|---|
| `PwNat.TaskCtx(ids)` | adapter World and Scripts | below 0: counted as a script | host global 0x11D4BBC (rows both editions) | built |
| `PwNat.Open(id)` | NatOpen | refuses, lot stays | `PwNatOpen` rows (retail 1.67: 0, answers -10) | built |
| `PwNat.Start(ids)` | NatStart, after the seed | 0 = started, else ended | `PwNatStart`, `g_pwOps` | built |
| `PwNat.Slice(us)` | NatSlice | 1 more, 0 done, below 0 ended | `PwNatStep` | built |
| `PwNat.Abort()` | NatClose, FreeBuffers | none | `PwNatDrop` | built |
| `PwNat.Hand`, `PwNat.Seal(take)` | adapter Seal phase | see order below | `clouded-pw-ic.inl`, `clouded-pw-row.inl` | written, WIP |
| `PwNat.Ready()` | Ready, PwOn log | false: no take | none | constant false |
| `PwPackNat.Post/Row/Poll/Cancel` | adapter | Ready still false | same | written, WIP |
| `PwDoorsNat.Take(lot, into)` | Doors | below 0 unknown | `ClDoorsTake`, only on `feature/save-pagefree-1231` | NOT built: EA 1.69 record layout unread |

## Seal and pack order (chosen 2027-01-01)
Native needs: the script chunks carry the take number and must be complete before the first seal step; `PwPackMeta` before the post.
One take, sim thread, one row per game step:

| State | Who calls | Can refuse | Refusal or cancel undoes |
|---|---|---|---|
| open | adapter Open: doors first (unknown refuses), then `PwNat.Open` | yes | nothing opened |
| records | `Start`, `Slice` until 0, managed `RecStep` | yes | writer session, temp |
| hand-over | Seal phase, after `RecSeal`, statics, EA queue: `PwNat.Hand(take, script, doors, count, census)` | second hand-over, no memory, bad doors | session, script buffer, meta slot |
| seal | `PwNat.Seal(take)` once per slice: 1 again, 0 temp complete (native steps 1, 2) | any step | same, and the temp |
| posted | `PwPackNat.Post(take)` (native step 3) | before "temp complete", twice | same; the job's buffers stay the job's |
| polling | `PwPackNat.Poll(take)`: 0 pending, 1 page in place | job failed | the pack job deletes its files |
| swap | `PwPackNat.Row(take, lot)`: only after Poll said 1; publishes the row | set full, lot has a row, keep or omit ids armed | `Cancel(take)` deletes the page |

Cancel (save, travel, quit, page-in) at any state: `PwNat.Abort` and `PwPackNat.Cancel`, any number of times. A running worker only gets a
flag and frees its own buffers when it ends. The lot stays loaded, its last good page is not touched (a new page has its own generation).
The seal step budget is native's: EA's script session and the read-back are one call each (`us` is logged).

## What is missing
- WIP commit 2027-01-01 (context cap). NOT run: native compile (Steam, EA 1.69, retail 1.67), ts3fixes against both assembly sets,
  suites pwnative, pwcheck, pagewriter/adapter, cloudednativeguard. pwnatbodies with `--mutate`: see `C:\ts3wt\_selftest-logs\sealhook-0101-pwnatbodies.log`.
- `clouded-pw-row.inl` (meta, doors global, row) has no offline test; only its callers run over fakes. `ClRowPublish` is shared with `OutWrite`: review the diff.
- Unverified: `PwRecordWrite` stream bytes equal the script resource the pack job wants; the new icalls kept ic version 24 (24 unreleased).
- Doors (static RE): read the EA 1.69 record writer 0x663AE0 body: first 16 bytes are the two door ids, and +0x10 marks version 3 (docs/1060 §11.19: inferred).
  Table, lock and node offsets are verified there.
- Besides these: `kSealCounted` false, `PW_PACK_BUILT` as merged, `PwLot.Slice` (drop record) unfilled, shadow compare unwired, WP0 game probe of the record call.

## Tests
`tools/selftest/pwnatbodies/run.ts [--mutate]`: icalls over fakes, plus a source check that switch 0 reaches no new icall.
TaskCtx itself (missing address, faults, mutants) is in `pwnative`.
