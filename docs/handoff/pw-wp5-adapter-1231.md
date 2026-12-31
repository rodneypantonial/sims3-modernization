# Page writer WP5 adapter: results and WP1 signatures (2026-12-31)

Continues "Second half: the adapter" in docs/handoff/pw-wp5-1231.md, which has the design, the switch and the list of what is missing.

## Test results
- `node tools/selftest/pagewriter/adapter.ts --mutate`: 98 checks ok, 16 of 17 mutants killed. "no stamp" is not proven: its exe ends with 0xC0000005, cause not looked at.
- `tools/selftest/pagewriter/run.ts` ok (306674 checks); `tools/selftest/pwcheck/run.ts` native ok, managed 195/195.
- Game compiles, EA 1.69 and Steam 1.67: rc 1 on one error (`PwLot.Before`, wrong type). The unused field was removed; the result of the compile
  after that was not read. Run both again first: `tools/setup/build-fixes.ts` with `TS3_REF_DIR` and `TS3_BUILD_DIR` as in pw-wp3-1231.md.

## WP1's real functions (feature/pw-wp1-1231 @ 3ddb2481c7): the stubs do NOT match them yet
Told by the coordinator at the end of the session, not read in the code. The stubs keep refusing until that branch is merged.

| Native | Now in `PwNat` | To change |
|---|---|---|
| `int PwNatOpen(DWORD lot, ClU64 id)`: 0 open, -10 address row missing, -11 busy, -12 to -18 an opening step failed, -19 fault | `Open(ulong lot, ulong[] ids)` | take `(uint lot, ulong id)`; read there what the DWORD is. Every code but 0 already refuses (`native-open <rc>`) |
| `int PwNatSeal(PwNat* t)`: 0 page complete in `g_pwEa.temp`, not renamed; -1 wrong phase, nothing touched; -2 to -5, -19 fault, -20 script session did not end: closed and thrown away | `Seal()` | every code but 0 already ends the take (`native-seal <rc>`) |
| `void PwNatAbort()`: the close, safe in any state and twice | `Close()`, also called by `FreeBuffers` | bind `Close` to it |

The adapter must do the lot and world checks, the managed seed, the page row and the rename. The rename belongs in `IPwPort.Swap`, after both final checks.

**Check first:** `PwTakeRun` calls `CloseNative` when the bit Native is cleared and `FreeBuffers` when the bit Bufs is cleared. If either comes after a
good seal and before the swap, a `Close` bound to `PwNatAbort` could throw the finished temp page away. Not checked.
The real `PwNatOps` are another agent's work.
