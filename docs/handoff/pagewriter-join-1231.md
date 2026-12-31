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
