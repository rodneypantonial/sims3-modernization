# Save guard: no doubles from a second load (2026-12-13, WIP, not run in the game)

Branch `bugfix/save-paged-empty-fix2-1212`. Answers R1, R2 and part of R4 / R6 of the review `save-empty-lot-review2-1213.md`.

## Done (native, builds, native selftest passes; NO mutant proof yet)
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
1. **Native mutants**: 30 are in `tools/selftest/rhcloud/native-mutate.ts` (their names hold a colon), each text found exactly once. Only numbers 11 and 12 ran, both killed; a build took minutes beside the game run at low priority. Run `node tools/selftest/rhcloud/native-mutate.ts --grep ":"` on a quiet machine; a failed build (/WX) or a survivor needs a look.
2. **Queue mutants**: the four new `NEVER_LOG` markers in `queue.ts` did not run (self-check passes).
3. **EA 1.69 bytes**: `ts3addr-check` passes, every address of `ClBesideSkip` has a non-zero 1.69 row. Bytes NOT compared: both exes in `game-copy/ea` are encrypted on disk and `probe-out/ts3-ea169.bin` (docs/230) is gone. Take the image again, then check the rows and the offsets: object +0x18 / +0x28, transform +0x30, context +0x28 / +0x2C with 0x18-byte rows (`0x95ADB0` / `0x95ABA0` have no row, they are read for layout only). Until then no 1.69 release with the skip on.
4. PLAN.md, fix ledger, docs/51 rows, full selftest-all, gate-check, build registration.

## Pre-mortem
- The keep gate (KeepObjects=1) still uses twins destroyed in EA's tail, not this path.
- A page smaller than EA's few fix-up objects is now left out with an earlier manifest (backstop cost).
- EA 1.69: all addresses used were in the map already; not byte-checked (open point 3).
- A spawn placed on a half loaded lot counts as its content and can hide one lost object of a lot compared by count only.
- A lot whose page always fails makes every save wait the 10 s ceiling before it is refused.
- The last try can leave a doubled placeholder or spawn on the lot; the alternative is the lot's whole content lost.
