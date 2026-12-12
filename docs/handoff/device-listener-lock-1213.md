# Handoff: device listener lock (2026-12-13, first agent: code written, NOT wired, NOT compiled, NOT tested)

Branch `bugfix/device-listener-lock-1213` off merge/integration-1212d 36529f73f, worktree `.claude/worktrees/device-listener-lock-1213` (game-copy junction linked).
Cause and proof: `docs/handoff/stale-device-listener-1213.md` on research/stale-device-listener-1213 (d8c3670da); bring that file in with the merge.

## Done
- `native/ts3native/devlist.cpp`: the whole fix. It is not included anywhere yet, so this branch builds as before without it.
- Reserved with the registry tool: native **v237** `0x6D2C-0x6D4B` (8 int32, `native-v237`) and docs/51 **§847**. These are native counters; the Lenovo's 9340+ range is ts3fixes slots.
- Addresses: Steam 1.67 bytes read [verified]. Retail 1.67, mapped with `tools/exe-addr-map.ts`, each an exact and only match: add `0x00610BB0`, remove `0x00610C00`
  (search `0x00610B00`, unlink `0x00610B60`). EA 1.69: the tool finds nothing, both exes in game-copy/ea are encrypted and no decrypted image is here.

## Design
- Add and remove share one critical section. Under it run only `DlCheck` (loads and stores) and EA's code, whose callees `0x619B60` and `0x6104B0` call nothing
  [verified disassembly]. Log runs after the unlock. So the lock is a leaf and cannot be part of a cycle.
- Before EA's code runs, forward and backward chain are compared. On damage prev pointers and tail are rebuilt from the forward chain. A remove of a node that is missing
  forward therefore leaves no reachable pointer to it. The node's own links are not followed: they can name freed memory. This is stricter than "unlink over its prev/next".
- A lost tail that still ends the list is linked in again, so it keeps its device-reset call.
- Lost / reset walkers `0x610590`, `0x610D69`: left without the lock. Callbacks of 19 classes run inside; neither holding the lock nor a copy of the list is proven safe.

## Open, in this order
1. `ts3native.cpp`: after `spFiberFreed` add `LONG resV236[6]` (+0x6D14, v236 is reserved by clouded-hb-sailing-1211, not on this branch), then
   `volatile LONG dlOn, dlAdds, dlAddsSim, dlRemoves, dlRemovesSim, dlWaits, dlRepairs, dlRescued` (+0x6D2C). Block size 6981 -> 6995 in every
   `sizeof(Ts3nCounters) == 6981 * 4` (ts3native.cpp, selftest.cpp, *-test.h) and in the comment at line 719; a layout assert for v237. Names also in `tools/probe/agent.js` (counter list, line ~1741).
2. `#include "devlist.cpp"` after cullrace.cpp (line ~6822), `ApplyDevList(ini)` after `ApplyCullRace(ini)` (line ~7352), `DlSummary()` in the 60 s block of `hitchsum.cpp` (line ~323).
   That block only runs with [HitchAttr] active: check its default.
3. Address rows: ea169 `{0x00610500, 0}`, `{0x00610550, 0}` + two `// unresolved:` lines; retail the two values above; raise `ts3addr_count` in both. `node tools/ts3addr-check.ts`.
4. `ts3native.ini` [EaCrashFixes] `DeviceListLock=1` with a comment; `tools/ini-sections.json` EaCrashFixes += devlist.cpp; `tools/ea-ini.ts` result; docs/68 row; version line.
5. `devlist-test.h` + selftest.cpp: C copies of EA's add / remove with yields between loads and stores; two threads (one adds, one removes) must end with a whole list
   and 0 repairs, and fail without the lock. Single cases: lost tail removed (tail moves back), lost tail kept at an add (linked again), damaged prev, healthy list unchanged, `DlArm(false)` = SKIP and no patch.
   Mutants: no lock, no check at add, no check at remove, leaving node rescued, tail not rebuilt, prev not rebuilt, rescue without the end test, armed on 1.69. Record with `gate-check.ts --record-mutation`.
6. docs/51 §847 (I-1213-1..4 from the cause handoff), docs/registry.md v237 row text, docs/index.md, PLAN.md, `docs/data/fix-ledger.jsonl`, pre-mortem and static review (gate rows 2, 3).
7. Crash triage entry: return `0x59386B` in FrameDb_DrainEvents, SimBuilder vtable `0xFE46A0`. `docs/data/triage-known-causes.json` (on=verdict, known, fix = commit) fits;
   `tools/harness/known-causes.json` does not: it matches a fixed fault address and makes the job VOID, here the fault address is on the heap. The real crash line for `cases` is in the chain log
   `probe-out/queue/chain-save-empty-lot-1212-1.log`.
8. Compile Steam, then EA, one at a time at low priority; native selftest; touched selftests; gate.

Live proof: one healthy save / reload job (sv-healthy-saveload of save-empty-lot-1212) on the new build: `devlist:` line with adds (sim) > 0, removes on main, repairs 0. This also settles I-1213-2.
