# Page writer join (branch merge/pagewriter-join-1231, 2026-12-31)

Base `feature/pw-wp5-adapter-1231` @ 87caaae7c8 (its worktree then had uncommitted edits, not taken).
Merged: adapter d32280fc0b, `bugfix/pw-take-review-1231` cbf288d750, `feature/pw-wp1-1231` 65882cbac0.
Only conflict: `LOCAL_ONLY` in `tools/selftest-all.ts`, both lines kept.
Not merged: later commits of the adapter and take branches, pw-check-review, save-pagefree, recloud-tasklots.

`tools/setup/build-fixes.ts` already compiles with `/define:TS3_PAGEWRITER` in the base: no temporary edit is needed.
`PwNat`, `PwPackNat` and `PwDoorsNat` still refuse in C#: WP1 added native code only, no icalls, so `kIcVersion` is unchanged.
`PwNatOpen` returning -2 reaches the runner as a refusal (`native-open -2`): the lot stays loaded, pause as for any refusal.

## Adapter duties (pw-take-review-1231.md)
| Duty | State |
|---|---|
| `OutOfPlay` | Returns false: no known state is wired, so EA's writer is never taken |
| Ask `OutOfPlay` again before `EaWrite` | Done in `PwPlay.After`: back in play calls `Step()` |
| `Mended` | OPEN: logs `pw-own mended`, the half-out booking stays (a page-in brings only what is missing) |
| `Whole` | Done for a page-in with rc 0 (`SgPageInEnd`) |
| `Broken` | Done for the re-cloud (`half-out` refusal). OPEN: save hook and other cloud writers |
| `HalfOut` on an unswapped lot | Done: uses the take's drop record (`L.Slice`); no record = false, asked again |

None of this has run in the game, and no take gets past `Ready` (`native-writer-missing`), so no lot can be half out today.
The new lines in `CloudedPwAdapter.cs`, `CloudedRecloud.cs` and `CloudedSaveGuard.cs` have no test of their own.

## Open
Contract items 1 (half-out lot in the save matrix) and 5 to 8 were not re-checked against the adapter.
pwnative and take mutant lists were not run. No gate, no game run.

## Final check joined (second session, 2026-12-31)
Merged `bugfix/pw-check-review-1231` 63d1a6dcdd, no conflicts. Connecting lines, all in CloudedPwAdapterCore.cs:
`Hold` for every page object right after the baseline `Seal` in Open (refuses the take), `Drain` at every slice and every pack poll.
CloudedPwCheck.cs lacked `using Sims3.Gameplay.Core` (the merged tree did not compile). The fake game in PwAdapterTest.cs
follows the new contract (`StaticsDiffer` answers n, the hash writes `info[0]`, `PwCap`, `LotObject`, `Children`).

Contract answers (from the code):
- Seal runs before RecOpen: `PwAdapter.Open` calls `PwCheckCore.Seal` in phase Open; `P.RecOpen` is in phase Seed, a later slice.
- The record writer's Free (`PwRec.Close`) does not run before the final check: the take drops `PwState.Records` only when it
  swapped, gave up or undid (all after Check; Again runs in Confirm, before the swap). Shadow: closed after Check answered.
  A failed `PwRec.Open` frees at once, and that take never reaches Check.

Results: pwcheck 240/240 managed + native ok, adapter 169 ok, pagewriter run.ts ok (473609), recloudwriteslice ok, pwnative 0 failed,
build-fixes rc 0 for EA 1.69 and Steam 1.67 (0 unresolved; TS3_BUILD_DIR must be absolute).
Adapter mutants 29/30: `no pause` survives, and did so on a1c1a55f4d too (25/26). `PwPlay`'s own pause needs the EaWrite phase,
which `OutOfPlay() == false` never reaches: not looked into further.

Open: `Hold` is one unsliced call over all page objects (not measured; counted by the 200 ms budget, over = no swap).
`PwGameWorld.StaticSlots` and `States` are still not filled, so a real Seal refuses with `statics`. No gate, no game run,
no asi compile (native files are as merged), pwcheck and take mutants not rerun.
