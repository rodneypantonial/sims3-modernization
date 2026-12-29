# TestClCacheRandom slow (minutes): measured, not fixed

Branch bugfix/cache-selftest-speed-1229 from d1439b045. No code change. Machine at 100% CPU during all runs.

## Measured [verified: temporary counters, `selftest.exe --clcache` calling only this test]
- Per run: 216,000 lot-memo checks; 6,038,700 VirtualQuery calls (ClFindLotIn 4,540,823, the oracle walk
  ClCollect 1,497,877). Mean region returned 14 KB. Lot memo: 112,112 hits, 95,509 walks.
- VirtualQuery is the time: 10.1 of 12.3 s in a normal run; 379 of 383 s in a slow run. Pair-index part 0.04 s,
  the test's own linear search 0.03 s.
- Normal run: 8-13 s (about 1.7 us per call), also after all earlier selftest.cpp tests (prefix run: 8 s).
- Slow run: a byte copy of the same exe under a new name: 383 s (63 us per call), kernel time (136 s kernel vs
  3.6 s user after 174 s). So the cost depends on the exe file / process, not on the test's data or earlier tests.

## Not proven
- Why a new exe file gets slow VirtualQuery. Inferred: Windows Defender (the only AV listed) treats an unknown
  image differently. Verified: the second run of that same new file took 12 s, so only the first run of a new exe is slow (which
  is every gate run, since it builds a new exe). Not tested: private vs image
  memory in a slow process (the vqbench microbenchmark ran only in a fast one).

## Game
- ClFindLot (sim thread): a memo hit costs 2 VirtualQuery (world manager, node), about 3 us at 1.7 us per call; a
  miss walks the tree at about 1 per lot/layer node plus 1 per non-null slot. Read in code, not measured in game.
  TS3W.exe is not a new file for each build, so the slow case is not expected there [inferred].

## Next
1. In a slow process (fresh copy of selftest.exe), time VirtualQuery on image .bss vs VirtualAlloc'd memory.
   If private memory is fast there, move the test's fake world (lotm, laym, wmm, vec, junk in
   clouded-test.h) to one VirtualAlloc block: same seeds, cases and asserts.
2. If both are slow, the test cannot avoid it while it runs the real Readable; options are a Defender exclusion
   for the build output folders (Rodney's call) or a longer time limit.
