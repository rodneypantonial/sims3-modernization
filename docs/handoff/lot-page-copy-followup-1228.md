# lot-page-copy-followup-1228 handoff (base 73a0caaef, docs/1061 section 9)

State: point 1 is WIP. Points 2-6 not started.

## Point 1 (in this commit)
- `ClOtherWrite` / `CL_OTHER_WRITE`; `sealed()` in `ClPageFile` (cached and sync verdicts); `ClCopyProof` uses the row seal when the
  page header is another write's; `ClCopyMake` neither copies nor renews over such a page.
- Gen reuse closed: `ClNamedRows` (factored out of `ClPruneRun`), used by `ClNextGenIn`.
- Test `TestClPageFile` in clouded-test.h.
- Verified: the 1.67 selftest.exe compiles (it started). NOT verified: `--clouded` never finished; stopped after 173 s CPU.
  Unknown whether it hangs or is only slow; compare with the base first. Not checked that the new test fails without the fix.
  EA 1.69 not compiled.

## Remaining (read from the code at base)
2. `ClPageFile` sync read drops `ClReadAll`'s err: answer `CL_COPY_BUSY` when the page or header is locked and no copy is used.
   `ClReadAll` turns a failed `ReadFile` into ERROR_READ_FAULT, losing ERROR_LOCK_VIOLATION: keep GetLastError() there.
   Treat only sharing/lock violations as locked. `CoRunCheck` (clouded-offload.inl ~121): set `r[5]=0` on a lock so it is not cached.
3. `ClPageOrCopy`: sample `g_clCopyPending` before reading; while set, do not store `copy = -1`, return busy. `!why` clears `d->copy`.
4. Simplest: in `ClPageFile` trust a cached verdict only when it is good (`hit && !cached && !g_coVerify`); re-read bad ones.
5. `ClKeepDamaged`: when all nine names are taken, replace `.damaged9`.
6. `ClOutBeginImpl`: return -8 while `g_clCopyPending`. ini `PageCopy` comment (ts3native.ini ~3298): "a page whose header cannot be
   read is refused" is wrong when the row holds a stamp (the copy is used); add the other-write case.
Test for copy + Offload verdict cache still to write (`CoVerPut` / `CoCheckTake`).

## Build
selftest only: cl /O2 /MT /W4 /WX /wd4505 selftest.cpp kernel32.lib /link /BASE:0x20000000, then `selftest.exe --clouded`.

## Merge points with step 6a (feature/lot-repair-page-1228), not merged
`ClPageFile`, `ClCopyProof`, `ClCopyMake` (clouded-pagecopy.inl), `ClPruneRun` (manifest loop moved to `ClNamedRows`), `ClNextGenIn`.
