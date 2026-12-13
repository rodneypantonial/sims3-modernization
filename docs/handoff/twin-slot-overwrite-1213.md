# Handoff: twin takes the slot of a live object (bugfix/twin-slot-overwrite-1213, 2026-12-13)

State: WIP. Native fix written with a selftest case; the managed detection, queue rules, mutants and docs are NOT written. Nothing was run in the game. Base: dev `merge/integration-1212e` at 7d3a8240c.

## Findings
- [verified, capstone 1.67] Resolver `0x95ABA0`: walks the rows at transform context +0x28 / +0x2C (0x18 bytes: child id, parent id, slot, +0x14 occupy flag, +0x15 bone), skips a row whose child or parent is not found, writes child +0x30 = parent and, with the occupy flag, slot +0x1C = child (`0x80DAC0`) with no occupied test.
- [verified] Detach `0x959FC0` clears slot +0x1C only when it holds the object that leaves (0x95A0C2). So the twin takes the slot and its destroy leaves it empty.
- [verified, source] The page-in with the keep gate (gate 2) makes a twin for every record whose id is live, and for a kept object the game destroyed since.
- [verified, docs/370 and source comments] The keep set is the rabbit holes and `IRoleGiver` objects, closed over parent and child links. Parent and child are therefore kept together, so the general case is real: every kept object in a slot of a kept parent loses its slot entry at a keep page-in, not only the movie set piece. Examples to expect [inferred]: a register on a counter and what else stands on that counter, vehicles in a kept parking space or rack.
- What a player would see [inferred]: the object stays where it is, but the game reads its slot as free, so a Sim can put another object into it.
- Lots paged out whole keep nothing, so they have no such case [inferred]. An object carried off to another lot has a live id too; on a gate 2 page-in its twin would take and then empty its old slot [inferred].
- Beside skip (`ClBesideSkip`): the fresh object is destroyed at once, so the resolver skips its row: no overwrite [verified, code]. `ClBesideLink` hands the row over when the live object has no parent; if another object stands in that slot by then, the resolver overwrites it [inferred]. This is for the owner of `bugfix/beside-link-script-ctx-1213`; that function is not touched here.
- A record that loads as itself (no twin) into a slot another kept object took meanwhile also overwrites it. Not fixed; the detection below must report it.

## Done
- `clouded.cpp`: `ClTwinLinkDrop`, called in `ClCreateBody` for act 2 only. It removes the twin's row (the last one of the transform context, found by vtable `0x0104486C`). Switch `[Clouded] TwinLinkDrop`, default 1, active only when clouding is live. Line per page-in: `clouded: twin-links dropped lot=.. n=..`.
- Only the twin's own pending row is removed. No live object, no Sim and no household object is written.
- `clouded-test.h`: case §220.5c (switch off, no row, older row, own row, script context, empty vector).
- EA 1.69: vtable `0x0108F87C` from `docs/handoff/save-beside-skip-1213.md` on `bugfix/beside-skip-ea-1213` (V-1213-bs2, not merged here). Added by hand to `ts3addr-ea169.h` and `ea169-overrides.csv`; retail is 0. `ts3addr-check` is green. Not compiled for EA.

## Open
1. Read the native build result (`native\ts3native\build.cmd out-tso`; the selftest had not finished when this was written).
2. Detection, managed (new file, for example `CloudedTwinSlot.cs`):
   - Take a baseline before the page-in: objects on the lot (`SpiVector(id)`) that really hold a containment slot of a non-Sim parent (`GetParentSlot`, not a bone, `GetContainedObject` = self). Call sites: the start of `RcBeforePageIn` (covers the one-call and sliced paths) and next to `SgBesideNote(id)` in `CbClearEnsure`.
   - In `CbFinish`, for each baseline object that is alive with the same parent and slot, the slot must still hold it. Place it before `RcFinish` in the `RcIsOut` branch, and after `CbPageInMovieSetPaired` in the born path. Clear the baseline where `sCbMsPar` is cleared.
   - A check without the baseline would report false failures: `Slots.AttachToSlot` has `occupySlot`, and an object attached with false names a slot it never holds [verified, decompiled signature and 0x95A822].
   - Line: `clouded: ERROR slot-lost lot=0x.. object=0x.. class=.. parent=0x.. slot=0x.. has=0x..`
3. `queue.ts`: `NEVER_LOG` keys for `clouded: ERROR slot-lost lot=0x\w+` and `cloudedborn: movieset-reslot .*ok=False`, with asserts next to the refs-lost ones (about line 2243). `ok=True` becomes a report line like `notJudgedLine`.
4. `CbPageInMovieSetPaired`: two `catch (Exception) { }` blocks; log lot, object and exception type.
5. Mutants: native in `tools/selftest/rhcloud/native-mutate.ts` (switch, row id test, vtable test, act 2 only); managed markers; a source pin that `ClCreateBody` drops for act 2 only (the selftest cannot call EA's create).
6. docs/370 §220.5c, docs/51 rows, PLAN.md, fix ledger, docs/index.md, then `selftest-all --changed`.

## Check for a reader
`ClLayerPost` runs EA's transform fix-up `0xAB5130` over the whole lot on a keep page-in. V-660-41 says it is not idempotent on live root objects for layers older than 0x12. Not checked whether kept objects can be moved by it.
