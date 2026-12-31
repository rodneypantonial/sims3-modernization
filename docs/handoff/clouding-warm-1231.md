# Clouding warm list 12-31 (docs/396)

Branch `feature/clouding-warm-1231` from merge/clouding-join-1231 @ 9fb9bab60b. No game run, not pushed, not gated.

## Done
- `OUR_FILES` (tools/jit-cloudwarm.ts) now also takes Far* (far Sims, far events, NPC party), Desim*, ErrorTrapCloud*; repro / check / oracle files stay out.
- List regenerated: 1228 rows (778 ours) before, 2933 (2377 ours) now. Exclusion rules unchanged.
- `JIT_CW_SET` 4096 to 8192 (static_assert), `JIT_CW_PEND` 2048 to 4096.
- ini comment: the "not run" note replaced by the 2026-12-28 numbers.

## Ours, excluded (census)
call-bound 3406; may yield (Y) 1677; delegate Invoke (D) 1094; .cctor 59; too many positions 1.
`RcGen`, `RcOut`, `CiOutGate`, `RcOutList`: may yield. `CiLate`, `CiWalkTypeOf`, `RcGenSim`, `CiWalk.Node` / `.Step`: delegate Invoke.
Warm: `RcOutBody`, `RcOutHours`, `RcOutIter`, `RcOutTry`, `CiWalk` `.ctor` (2 of 3) / `Again` / `Hash` / `PlayerFirst` / `Record`.

## General list (monojit-list.h), report only
No row for Simulator.CreateObject, Simulator.DestroyObject, OnLoadFixup or GameObject.Dispose. On the clouding paths only
DestroyObject was found in the census, and it is call-bound.

## Refresh the hashes on the final build (run from the repo root; G = main checkout's game-copy/assemblies, absolute)
    TS3_REF_DIR=$G TS3_BUILD_DIR=<abs>/build node tools/setup/build-fixes.ts
    node tools/managed-callgraph.ts build --asm $G --mods build --out build/cg
    node tools/jit-cloudwarm.ts census --refresh --index build/cg/index.json --asm $G --mods build \
      --emit native/ts3native/monojit-cloudwarm.h --norm-tool <main checkout>/native/ts3native/out/selftest.exe
`--refresh` not run here; the full census (same command without `--refresh`) was, and it also picks up new methods.
Then rebuild ts3native. Order matters: ts3fixes first, then census, then native.

## Budget (decision open)
The 12-28 run compiled 524 of 1228 rows, about 3.25 KB a body. At the same share the 2933 rows are about 1250 bodies and
4 MB, over CloudWarmKB=3072 (inferred). Bodies past the budget are refused and stay interpreted: no stall, compile stays
queued off the load screen, 500 us a tick. Maximum without growing CodeKB is 3584 (CodeKB/4), taken from general bodies.
ini budgets unchanged.

## A game run must log
`OK   mono jit cloud warm ... 2933 rows`; `jitwarm: ...` compiled well above 524, `load screen 0`, `max` per tick near 912 us,
`queue full 0`; the count of `refused` / "CloudWarm KB used up" / "method table full (CloudWarm)" says whether to raise the budget.

## Tests
- `node tools/jit-cloudwarm.ts --self-check` rc 0.
- `build.cmd` to build/native: ts3native.asi and selftest.exe built, no FAIL line, but its full self-check run hit the 600 s
  timeout (rc 124), so it is NOT confirmed complete: rerun it.
- `selftest.exe --monojit` rc 0. No compile-time budget check exists for the warm set beyond the per-tick drain budget (inferred).
- Not run: selftest-all, gate-check, cloudwarm mutation runner. No build registered in builds.json. docs/396 counts not updated.
