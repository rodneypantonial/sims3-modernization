# lot-page-copy-followup-1228 handoff (base 73a0caaef, docs/1061 section 9)

State: points 1, 2 and 3 done, `selftest.exe --clouded` (1.67) passes (base 14 s, head 15 s; a 360 s base run and the earlier
killed run were slow, not hung). Points 4-6 not started.

## Point 2
- `ClLocked` (sharing / lock violation only). `ClReadAll` keeps the `ReadFile` error. `ClPageFile` answers `CL_COPY_BUSY`
  when the page or header is locked and no copy is used; `CoRunCheck` does not cache such a verdict. Test in `TestClPageFile`.

## Point 3
- `ClPageOrCopy` samples `g_clCopyPending` before reading: while set, a bad page is busy and no `copy = -1` is stored;
  a good page clears `d->copy`. Test in `TestClPageFile`. Point 1 test: each of its 4 parts reverted makes it fail.

## Open: selftests that failed in the gate triage on this branch (reported by the coordinator, not looked at)
- cloudedini: `Clouded.PageCopy` missing in PARTNER or ALONE.
- cloudedindex: its pattern expects `g_clGen++` at the row add.
- rhcloud: its pattern expects `row.flags = ClPageRowFlags(keeps)`.

## Remaining (read from the code at base)
4. Simplest: in `ClPageFile` trust a cached verdict only when it is good (`hit && !cached && !g_coVerify`); re-read bad ones.
5. `ClKeepDamaged`: when all nine names are taken, replace `.damaged9`.
6. `ClOutBeginImpl`: return -8 while `g_clCopyPending`. ini `PageCopy` comment (ts3native.ini ~3298): "a page whose header cannot be
   read is refused" is wrong when the row holds a stamp (the copy is used); add the other-write case.
Test for copy + Offload verdict cache still to write (`CoVerPut` / `CoCheckTake`).

## Build
selftest only: cl /O2 /MT /W4 /WX /wd4505 selftest.cpp kernel32.lib /link /BASE:0x20000000, then `selftest.exe --clouded`.

## Merge points with step 6a (feature/lot-repair-page-1228), not merged
`ClPageFile`, `ClCopyProof`, `ClCopyMake` (clouded-pagecopy.inl), `ClPruneRun` (manifest loop moved to `ClNamedRows`), `ClNextGenIn`.

## review of points 1 to 3, open
Review of 73a0caaef..d3fb4f696: PASS, no blockers. Lines at d3fb4f696, native/ts3native/clouded.cpp unless named.
1. :2271, :2383, :2491: a locked page with a cached "good" verdict is not busy: ClOpen fails, ClOpenFail returns -6, ClBadSet
   marks the lot bad and it never clouds again. Fix: ClOpen failing on a paged row probes the open, -8 on sharing / lock violation.
2. :2265-2270: stamp check fails open: a failed second header read passes another write's page. Fix: `seal` set and header
   unreadable = CL_COPY_BUSY; uncached path compares with the `h` bytes already read, before free(h).
3. :2550-2554, :819: one unreadable manifest turns off the generation reuse guard for every lot. Fix: ClNextGenIn skips only
   the bad manifest; prune keeps fail-all.
4. :2551: every OutBegin parses all born.* manifests on the sim thread (cost not measured). Fix: cache highest named
   generation per lot per world load, update at save.
5. clouded-pagecopy.inl:116 and ClCopyRun log: another write's page logs "the page fails its check"; own message.
