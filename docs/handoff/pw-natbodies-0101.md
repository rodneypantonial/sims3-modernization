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

## Proved (2027-01-01, second pass)
- Native compiles: Steam, EA 1.69, retail 1.67. Fixed: `PW_PACK_BUILT` was never defined, so Steam and EA did not compile. It is now defined after `clouded-pw-pack.inl`.
- `ClRowPublish`: EA's OutWrite path matches 3f272abbb5 (same order and error paths; only the page counter now rises before the keep-row log line).
- Script resource: the assumption holds. A real page has 06B981ED, group 0, instance 1, unpacked header u32 0x500 + "OBJS"; the managed stream writes that header and its tables, and the pack job takes type 06B981ED instance 1.
- `clouded-pw-row.inl` has a test (`pwrow-test.cpp`). Test gap fixed for the mutant "cancel leaves the session".

## What is missing
- Run 2027-01-01, all pass offline (logs `C:\ts3wt\_selftest-logs\natbodies-*-0101.log`): ts3fixes compile against `assemblies` and `assemblies-ea169` (0 unresolved refs; `portalplan-test` skipped, no MonoPatcher package); pwnatbodies `--mutate` 44/44; pwnative; pwcheck; pagewriter; adapter `--mutate` 42/42; cloudednativeguard with `--self-test` 12/12, 109 sites, 0 unguarded. Only test files needed fixes.
- NOT run: `--mutate` of pwnative, pwcheck, pagewriter.
- Object count, open: the offline host (`feature/pw-offline-0101` @ 97fc6982cf) gave count 0 for an empty root list and 3 with 3 tokens, not the expected 1. It uses stand-ins, so measure the real number in the game before `kSealCounted` may be true.
- Doors, not built (static RE done):
  - `PwDoorsNat.Take` still answers -1. Recipe: memory lanes/pw-doors-0101.md. The merger fix (zero ids, no resource in the save) and tests are not started.
  - Symbol lists are Steam 1.67. `TS3A` rows exist in EA 1.69 and retail for 0x8292D0, 0x4E16F0, 0x4E17B0; LtFind (lotfd.cpp) is shared.
  - EA 1.69 checked in the exe (game-copy/ea169): copy function 0x633790 reads index A `e+0x18`, B `e+0x1C`, portals `e+0x44`..`e+0x48`, id `+8/+0xC`, version flag `e+0x20`. `e+0x8D`: setter 0x633090 and clear 0x6330E0 (Steam 0x631AF0). So the recipe offsets hold on 1.69.
  - Retail 1.67: entry offsets and `e+0x8D` NOT checked (no retail exe here): answer unknown, for example `TS3A_PICK(true, true, false)`.
  - `LtFind` gives a null entry for the active lot too: answer unknown there, not "no doors".
  - Door-ness of a nonzero id is best checked managed (in the page ids and a door object).
- `kSealCounted` false, `PwNat.Ready` false, `PwLot.Slice` drop record unfilled, shadow compare unwired, WP0 game probe of the record call.

## Tests
`tools/selftest/pwnatbodies/run.ts [--mutate]`: icalls over fakes, plus a source check that switch 0 reaches no new icall.
TaskCtx itself (missing address, faults, mutants) is in `pwnative`.
