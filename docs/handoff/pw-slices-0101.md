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
