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

## Open, in this order
1. Point 2: `CloudedSaveGuard.cs:124,141,144`, `CloudedBorn.cs:1620`, `CloudedSliced.cs:150`: let a partial lot retry only when `Reserve(15) == 1`. A lot still partial stays refused. `SaveGuardTest.cs:194`, mutants in the file head.
2. Native mutants: add to `tools/selftest/rhcloud/native-mutate.ts` (one build each, about 25 s): key compare off, on-lot check off, destroyed bit ignored, pair kept, collision not taken back, fresh object not destroyed, link without the parent check, link for another object's row, `ClReloadWhole` `>=` to `>`, exact ignored, `ClFixupNewOnly` last check off. Also the last session's rules: `ClRowEnds` and `ClReloadTakes` (`CL_PAGED` term).
3. Point 4 (R4): deferred lot beside content on the last retry of a travel or move save; never household-born, never without a Lot.
4. Point 5 (R6.1): `SbBusy()` at the top of `SaveHook` (`DisposeSpread.cs:181`) for a normal save; R6.2 only if small.
5. Point 6: `NEVER_LOG` in `tools/harness/queue.ts`: `identity collisions=[1-9]`, `doubled=[1-9]`, `beside-lost=[1-9]`, with self-check cases and markers; check tonight's smoke and sv-core-saveload logs.
6. Managed compile, touched selftests, PLAN.md, fix ledger, docs/51 rows for the claims above, full selftest-all, gate-check.

## Pre-mortem
- The keep gate (KeepObjects=1) still uses twins destroyed in EA's tail, not this path.
- A page smaller than EA's few fix-up objects is now left out with an earlier manifest (backstop cost).
- EA 1.69: all addresses used were in the map already; not byte-checked here.
