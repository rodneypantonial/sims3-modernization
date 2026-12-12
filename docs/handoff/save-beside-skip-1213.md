# Save guard: no doubles from a second load (2026-12-13, WIP, not run in the game)

Branch `bugfix/save-paged-empty-fix2-1212`. Answers R1, R2 and part of R4 / R6 of the review `save-empty-lot-review2-1213.md`.

## Done (native, builds, native selftest passes; mutant proof: Open 1)
- **Point 1, `ClBesideSkip` (`clouded.cpp`)**: a record whose id is live on the same lot with the same resource key (obj +0x18, 16 bytes) is skipped. Other key or other lot: remap and log line as before.
  - The review's "answer 0 in `ClReserveRetry`" is wrong: `0x939B60` then returns before the record and the stream reads out of step (docs/370 §56 N4). So the record is read in full under a fresh id, the fresh object is destroyed at once (`0x939420`) and the create returns 0 with the report byte clear (docs/370 R1).
  - Contained objects [verified, capstone 1.67]: each is a record of its own. The transform reader queues {child id, parent saved id, slot} (`0x95ADB0`, context +0x28 / +0x2C, 0x18 bytes) and `0x95ABA0` resolves both by id, skipping a missing one. A missing child links to the parent that stands there. The skipped fresh object's row finds nothing.
  - A child loaded by the first try without its parent: `ClBesideLink` gives the row to the live child when its transform parent (+0x30) is 0.
  - Scripts [verified]: the drain `0x94FB60` and `ClBindRows` skip gone ids and bound components (+0x20).
  - [inferred] The other component contexts also name ids or tolerate a gone object. The append order of the lot vector is checked at run time (`ClFixupNewOnly`), else EA's whole fix-up runs.
  - Log: `identity collisions=N fails=N already-there=N`. Skipped records are not collisions and leave no pair, so counts and the census see the live object. `Reserve` op 15: skip is live; op 16: skipped by the last page-in.
- **Point 3, `ClReloadWhole`**: a paged row from an earlier manifest is not taken when the lot holds at least the row's count; line `paged row not taken lot=`.

## Done in the second session (managed compile passes, saveguard selftest 110 cases + 10 source checks)
- **Point 2**: `SgHold` = partial and `Reserve(15) != 1`. With the skip live a partial lot is tried again in play (its 5 s to 5 min backoff) and in a save. rc 0 / -21 clears mark, entry and question; still partial = refused. What stands on it is its own page: no kept spawn, no hidden ids (`SgSpawns`).
- **Point 4 (R4.1)**: `SgLastTry` after the retry ceiling of a travel or town-move save, deferred rows only. Never household-born, without a Lot, or held. `CbClearEnsure` keeps placeholders in use and tells native the real object count.
- **Point 5**: R6.1 done (`DisposeSpread.cs` `SaveHook`, normal saves only). EA's failure message for that inner save is not shown, log line only. R6.2 (barrier left up after a save task died inside its sleep) not built: thaw in `CbStep` when the barrier is up, not travel, and the gate is stale.
- **Point 6**: `NEVER_LOG` in `queue.ts` (a `tools/harness` change: merge between game runs only). Seven guard logs of 12-12 gave no hit. They are from older builds without `already-there=`; that form is covered by the self-check only.
- Mutants, managed: `CloudedSaveGuard.cs` 86/86, `CloudedSaveGuardCore.cs` 37/37. After that run only the field `sSgLast` was renamed `sSgLastTry` (name clash the stub test could not see).

## Open, in this order
1. **Native mutants**: done 2026-12-13, 34 of 34 killed (numbers 11 to 44 of `tools/selftest/rhcloud/native-mutate.ts`, four new ones for the 1.69 switch). Two survived at first (another record's pair, a gone foreign lot) and got a test case.
2. **Queue mutants**: done 2026-12-13, all 17 markers of `queue.ts` killed. Three `NEVER_LOG` markers were not found at first: they ended in a newline and the checkout has CRLF; they match without it now. The mutation record of the new file blob is not written: run `gate-check.ts --run-mutants tools/harness/queue.ts` (about 25 min) before the merge gate.
3. **EA 1.69 bytes**: the skip is OFF on EA 1.69 until the list "For the Lenovo" below is compared. Both exes in `game-copy/ea` are encrypted on disk and `probe-out/ts3-ea169.bin` (docs/230) is gone here.
4. PLAN.md, fix ledger, docs/51 rows, full selftest-all, gate-check, build registration.

## Pre-mortem
- The keep gate (KeepObjects=1) still uses twins destroyed in EA's tail, not this path.
- A page smaller than EA's few fix-up objects is now left out with an earlier manifest (backstop cost).
- EA 1.69: not byte-checked, so the skip is off there (next section). A half loaded lot stays half loaded for the session and its saves are refused.
- A spawn placed on a half loaded lot counts as its content and can hide one lost object of a lot compared by count only.
- A lot whose page always fails makes every save wait the 10 s ceiling before it is refused.
- The last try can leave a doubled placeholder or spawn on the lot; the alternative is the lot's whole content lost.

## EA 1.69: off, and the list for the Lenovo
Behaviour on EA 1.69 now: `ClBesideArm` logs `SKIP clouded: beside-skip off: 1.69 not verified` once at start, the create site is not patched for the skip, `ClBesideSkip` answers false also when KeepObjects or RecordSkip patched that site, `Reserve(15)` is 0. So the old remap and its collision line apply, and `SgHold` keeps a partial lot from a second load and refuses the save.

**Switch on, one place**: `g_clBesideVerified = TS3A_PICK(true, false, false)` in `native/ts3native/clouded.cpp`, second value to `true`, only when every row below is equal. A different offset needs a `TS3A_PICK` at its use first.

Image: `python tools/probe/dump-image.py --out probe-out/ts3-ea169.bin --name Sims3Launcher.exe --wait 120` (docs/230), base 0x400000. Compare instruction by instruction; only rel32 and absolute data operands may differ. Never commit the image or its bytes.

### A. Addresses (EA column = the row in `ts3addr-ea169.h`, not byte-checked)
| Role | Steam 1.67 | EA 1.69 | Must hold |
|---|---|---|---|
| CreateFromStream | 0x939B60 | 0x939F20 | thiscall, 11 stack arguments, `ret 0x2C`; 0 = no object |
| its call in the record loop | 0xC71067 | 0xC703A3 | E8 to the row above; argument 10 is the report byte; a 0 return skips the push to the local vector (0xC7106E), and with report byte 0 it goes on to the next record (0xC710C6, 0xC710CB) |
| ReserveId, and its call | 0x9399F0, 0x939B94 | 0x939DB0, 0x939F54 | thiscall (lo, hi); 0 = id is live |
| id generator, its two calls | 0x7CFC00, 0x93968B, 0x9396D7 | 0x7D09A0, 0x939A4B, 0x939A97 | cdecl, one argument, 64-bit answer |
| FindById | 0x939560 | 0x939920 | thiscall (lo, hi), `ret 8`; 0 for a missing id |
| DestroyById | 0x939420 | 0x9397E0 | thiscall (lo, hi), `ret 8`; sets +0x28 bit 0x400000 |
| GetComponent | 0x935770 | 0x935BE0 | thiscall (mask), `ret 4`; 0 when absent |
| transform component key (data) | 0x11E9158 | 0x12431F8 | the mask the transform reader passes to GetComponent |
| script context vtable | 0x1043F8C | 0x108EF9C | the context `ClBesideLink` leaves out |
| transform fix-up | 0xAB5130 | 0xAB3D00 | thiscall (lot), walks lot +0x14 to +0x18 only (`ClFixupFrom` moves +0x14 during the call) |
| script drain | 0x94FB60 | 0x950240 | skips ids that FindById does not find |
| context set fill | 0x9375A0 | 0x937970 | set +4 = context count, +8 = pointer array |

### B. Functions without an EA row (layout only; find them by their callers or by a byte pattern)
| Role | Steam 1.67 | Near |
|---|---|---|
| object constructor | 0x9361D0 (stores from 0x9362B4 on) | EA 0x9365A0 to 0x936640, called from CreateFromStream (Steam 0x939F6C) |
| queue a parent row | 0x95ADB0 | after EA 0x950240 |
| resolve the parent rows | 0x95ABA0 | just before the row above; calls FindById twice, then GetComponent twice |

### C. Struct offsets
| Struct | Offset | Meaning | Steam instruction that shows it |
|---|---|---|---|
| object | +0x08 / +0x0C | id, low and high | 0x9362B4, 0x9362BB |
| object | +0x18 to +0x24 | resource key, 4 dwords | 0x9362C6, 0x9362CC, 0x9362D6 and the next store |
| object | +0x28, bit 0x400000 | destroyed | 0x939488 |
| object | +0x2C, +0x34 | component mask and array (inside GetComponent only) | 0x935770, 0x9357B3 |
| transform component | +0x30 | parent object | 0x95AC85 |
| transform context | +0x28 / +0x2C | begin and end of the parent rows | 0x95ADB3, 0x95ADBB; 0x95ABAD, 0x95ABB0 |
| parent row | 0x18 bytes: +0 child id, +8 parent id, +0x10 slot, +0x14 and +0x15 flags | | 0x95ADC6 to 0x95ADEE |
| lot | +0x14 / +0x18 | begin and end of the object vector | 0xC6F5D0, 0xC6F5D3 |
| world manager | +0x9C / +0xA0 | begin and end of the lot nodes (used by all of clouding already) | `ClFindLotWalk` |

Every Steam address in B and C was read again in the 1.67 exe on 2026-12-13 [verified, capstone]. The EA ranges in B come from the neighbour rows' deltas [inferred].

After the switch: the EA asi's log has no `beside-skip off` line, and one EA run of a half loaded lot shows `already-there=N` with `collisions=0`.
