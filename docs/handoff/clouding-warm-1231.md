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

## Budget
`CloudWarmKB` default (code and ini) 3584 since 12-31. Cap CodeKB/4 checked in `JitCwInit` (monojit.cpp); 3584 needs the
shipped CodeKB=14336 (code default 12288 clamps to 3072). The 12-28 run compiled 524 of 1228 rows, about 3.25 KB a body, so
2933 rows may need about 1250 bodies and 4 MB (inferred): bodies past the budget are refused and stay interpreted.
CloudWarmSlots stays 1352.

## A game run must log
`OK   mono jit cloud warm ... 2933 rows`; `jitwarm: ...` compiled well above 524, `load screen 0`, `max` per tick near 912 us,
`queue full 0`; the count of `refused` / "CloudWarm KB used up" / "method table full (CloudWarm)" says whether to raise the budget.

## Tests (after the 3584 change)
- `build.cmd` to build/native with its full selftest: rc 0, `selftest ok` (about 15 min, under the 1500 s limit).
- `selftest.exe --monojit` rc 0, `node tools/jit-cloudwarm.ts --self-check` rc 0.
- Not run: selftest-all, gate-check, cloudwarm mutation runner. No build registered in builds.json. PLAN.md not updated.
