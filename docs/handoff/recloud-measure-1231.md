# Re-cloud commit measurement (branch bugfix/recloud-measure-1231, base 9fb9bab60b)

## Lap lines that already exist (save matrix jobs of 12-29/30, EA laptop)
ms. "sum" is census to nativewrite: log-lines.ts cuts lines at 300 characters, so record (0.5-3.6) and **detach are missing**.
"other" is the remaining 14 laps together.

| Job | Lot | Objects | idsrelease | nativewrite | seed | fingerprint | task | other | sum | idsrelease share |
|---|---|---|---|---|---|---|---|---|---|---|
| stamp savematrix 12-29 22:20 smoke | ...CBEAE20 | ? | 502.6 | 284 | 169.8 | 136.8 | 31.5 | 51.4 | 1176 | 43% |
| stamp savematrix r1 12-30 02:36 smoke | ...CBEAE40 | 97 | 324 | 141.5 | 105.1 | 59.2 | 17 | 27.3 | 674 | 48% |
| same job, second commit | ...CBEAE40 | 97 | 314 | 146.6 | 98 | 16.8 | 20.3 | 31.8 | 628 | 50% |
| stamp savematrix r1 12-30 02:50 bp | ...11ED680 | 160 | 442.5 | 195.2 | 136.8 | 79.6 | 18.4 | 20.9 | 893 | 50% |
| stereo savematrix r3 12-30 01:38 smoke | ...CBEAE20 | ? | 342.3 | 170.5 | 111.9 | 93 | 22.2 | 37.7 | 778 | 44% |
| same job, other lot | ...11ED680 | 160 | 400.1 | 165.6 | 103.3 | 61.7 | 19.7 | 26.2 | 777 | 52% |
| stereo savematrix r3 12-30 01:53 bp | ...CBEAE40 | 97 | 339.5 | 137.4 | 109.6 | 57.4 | 18.6 | 23.9 | 686 | 49% |

- Largest part on every lot is **idsrelease** (stage ids-release, `CiOutGate`: the second Sim walk plus the id release), not the native write [verified].
  How much of it is the walk is not split by the lap [inferred: nearly all].
- Whether the "stamp savematrix" builds had a stamp switch on was not checked; if so their idsrelease includes it. The stereo rows are the safer ones.
- Lots of 97 and 160 objects only. No lap line for 250 or 734 objects was found.
- `recloud-write` split, us (lotsave / tablesave / teardown / readcrc / publish / rest): CBEAE20 246436/1319/2049/9433/4279/3265;
  CBEAE40 120656/1214/1737/6251/3744/2484 and 117973/803/1419/6955/3610/9507; 11ED680 171068/864/1370/7740/3089/3446.
  Read-back and CRC is 6-9 ms: under the 20 ms limit of design step 6, so that step is not worth it on these lots.
- `recloud-write-probe` (12-28, 9 lots): End 93-165 ms, before End 36-133 ms, seed 179-319 ms, 786-799 ms for the first lot of a session (statics scan).
  Native part outside End is therefore over 50 ms on all 9 lots: "under 50 ms" is not reachable by moving End alone.
- Logs: probe-out/queue of the worktrees recloud-stamp-1230, stamp-matrix-keepline-1230, matrix-lot-compare-1230, recloud-write-probe-1228.
  chain138 is an October chain and has nothing; recloud-stamp-1228-ea has no log in the recloud-commit-1228 or main folder.

## Why the smoke had 0 lines (test fault, both times)
1. 12-29 13:09: first page-out REFUSED busy (born second pass held the one slot), second refused "near a household Sim"; the repro checked neither answer (docs/handoff/recloud-commit-1228.md).
2. 12-29 16:31 (rerun1): "feed done" was printed, but lot 0x6C11001BA64BDBA0 did not page out in 360 s. The last poll answer was about ANOTHER lot
   (0x6C11001CCF084CC0, near a household Sim) [verified]. Other lots kept using the slot after "feed done" [inferred].
The timers work in the later lane builds (table above). For the failed builds the code has them, but no commit happened to prove it.

## Done here
- RecHash: one batch, so one set of threads per call, joined before return; 256 KB thread stacks. Normal value stays 1.
- With `cloudedrecloudstampshadow` on, each commit prints `recloud-hash: lot= nodes= bytes= unreadable= differ= ms1= ms8= ms1again=`.
  These hashes run inside idsrelease: subtract ms1+ms8+ms1again (and stamp-ms) from that lap in shadow arms. Walk nodes only, not the written records.
- Native test: 3000 records, 1, 2 and 8 threads give equal answers. **See the test state at the end.**

## Not done
1. Repro `recloud-commit-sizes-smoke-sv` / `-sv` (tools/harness/repros.json line 521169 on): until-wait as in 15c0bf028b, but the
   matched lot must be the target, not any lot: end on `recloud out lot=<target>` or FAIL; retry on a refusal or REFUSED, whichever lot it names; hollow after 300 s.
   `recloud-write-probe-sv` (branch test/recloud-write-probe-1228) did page out 0x6C11001BA64BDBA0 and 0x6C11001B93EA3970 on 12-28: compare its steps first.
2. Queue (none written): smoke, then about 60, 90, 250 and 734 objects. Known: 0x6C11001BA64BDBA0 (55), 0x6C11001B93EA3970 (104), 0x6C11001FE4606BD0 (278),
   0x7D6F001A00D62480 (734, festival lot: refused "festival window" on 12-29, needs an hour outside it). Smoke logRequire: `recloud-commit: lot=`, `recloud-write lot=`,
   `recloud-hash: lot=.* differ=0 `; stopQueueOnFail true. Shadow arms and plain arms apart. Then dry run and test-audit.
3. Version string bump, builds, suites recloud and cloudedidentity. A `[AutShadow]` worker may run during the 8-thread hash; differ= above 0 would show it.
4. Detach time: print the end of a lap line (longer cap or a shorter line).

## Test state
- Native EA/default compile (no DTS3A_TABLE) and `selftest --clouded` with the thread test: rc 0.
- ts3fixes was not built; suite cloudedidentity was started, see the agent report or C:/ts3wt/recloud-measure-1231-ci.log. No game run.
