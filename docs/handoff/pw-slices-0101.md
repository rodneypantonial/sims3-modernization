# Lane pw-slices-0101: slices for our own page writer (2027-01-01)

Branch `bugfix/pw-slices-0101` from `e2f61b2b77`. Stopped at the context limit. Built: only the step name in the log
(`pw-own ... longest=... total=... step=Seal-statics bytes=...`). **The slicing of finding 6 and finding 5 are not built.**

## Design for finding 6 (read in the code, not built)
- Seed: make `RcSeed` and `RcBuildStatics` (CloudedRecloud.cs) iterators that the old callers drive to the end. Yield in the object loop and the field loop; households in one slice. `PwRecordWrite.Open` needs a "more" answer and later calls through `Run`. Shadow: swap the token maps in and out per slice.
- RecSeal: split `RwsDriver.Seal` before `Unchanged()`, then hash in chunks, then tables. Safe: the final Check hashes all records again in the step of the swap.
- RecStale: same iterator as the seed's statics; sum `UsNamed`. The final Check repeats the whole compare in one call.
- NatSeal: `ClIcPwSeal` already answers 1 = again, so more native parts need no new version. Cut `PwNatFinish` after `sections` only when the script session is closed by then; cut stage 1 into finish, commit and `objectsOk`. EA's section writer and the commit stay one call each. pwnative-test.cpp counts the calls.

## Finding 5, a conflict
The native shadow open needs EA's row, so EA writes first and ours follows in the same step. Slices after that need the lot frozen longer and EA's drop delayed. Not decided. Smaller way: a 150 ms bound with a tunable for the smoke.

## State 2 (edits A and B built, WIP)
- A: RecSeal and RecStale run in parts of 50 ms (`kSealBudgetUs`). The final Check is unchanged and still hashes and compares everything in one call. Seed and Open are not cut: no simple cut.
- B: the shadow take ends over `kCloudedOwnPageShadowMs` (150) with `result=timeout-over-150ms`; the bound is asked between two steps.
- Passed: pagewriter adapter and stuck without mutants, recloudwriteslice without mutants.
- Not run: both mutant runs (anchors were edited), fixes builds for 1.69 and 1.67, pwnatbodies. The two pw-shadow-smoke-0101 queues do not raise the bound yet.

## State 3 (compiled, mutants run)
- The fixes build failed for 1.69 and 1.67 with CS0656: the game's mscorlib lacks what an `IEnumerable` iterator needs. `RcStaticsSteps` is an `IEnumerator<int>` now; both builds pass, 0 unresolved references.
- Mutants killed: adapter 95/95 and wiring 51/51, recloudwriteslice 193/193, pwnatbodies 71/71, recloud 347/347 (wiring 56/56 and 127/127), pagewriter 148/148.
- New test: a lost table entry gives no page (the count check in `RwsDriver.Seal` had no test). New mutant: the compare in `RwsDriver.Finish`.
- Three text pins were stale since e2f61b2b77 and were moved: pwnatbodies "PwBegin is not behind PwOn"; recloud "docs/399 S2 off path" (now 8 yields, the new one only after our own take) and "page recheck runs at the commit".
- EA's path with `cloudedownpage=0` (read in the diff, not run in the game): `RcBuildStatics` drives the iterator to its end in one call, same order, map and unread count; no added yield, pause or page recheck.
- Final Check, **estimate only**. Hash on a made-up heap (`pwcheck/run.ts --bench`, 40,000 records, 3.3 MB): 1 thread 29 ms, 8 threads 6 ms median, so about 0.15 to 0.7 us per record or 2 to 9 ms per MB; 93 ms with 1 thread on a loaded PC. Largest real page with a record count found in the docs: 486 objects, 6,211 records, so about 1 to 5 ms. A 4,000 object lot (assumed, 13 records each, 52,000 records): about 8 to 38 ms, about 120 ms loaded. The hash alone is not likely over 200 ms.
- Not measured: the statics compare (about 29,000 types) and `Children` in the same call. They decide whether the whole Check stays under 200 ms. The guard `kLastUs` refuses before the compare when the take's own times add up to more than 200 ms.
- Not run: selftest-all, gate, game. The two pw-shadow-smoke-0101 queues still do not raise the 150 ms bound.
