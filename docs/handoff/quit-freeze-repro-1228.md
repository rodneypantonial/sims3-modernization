# quit-freeze-repro-1228: what triggers the world-quit freeze (not found)

State 2026-12-29 10:40 PHT: repro and queue `quit-freeze-measure-ea` written, EA agent built (5606396dd), NOT RUN in game. Pre-mortem and static review: docs/12389.

Gate slot quitfreeze94 (base 4d036ac19, head 8bd81a3b99): selftest and build+queues PASS, only `docs` failed (design doc, PLAN.md, fix-ledger.jsonl untouched). This commit adds all three.
Left to do, nothing of it started:
1. Push the branch to `dev` (fast-forward); the gate checks that the head is on dev.
2. New slot quitfreeze95: copy of quitfreeze94.json with the new name and `sha`, same base.
3. After gate exit 0 and with a quiet machine: `arm70.sh quitfreeze95 quit-freeze-repro-1228 chain93-quitfreeze - quit-freeze-measure-ea.json`.

## Measuring run 2026-12-29 (chain93-quitfreeze, build b7935c2a6)
Harness FAIL only: it wanted 5 `final` lines; a quit that resets no Sim logs none. All 5 save+reload cycles ran, 0 script errors, quitsimreset off.

| quit | quitsimreset final | sync burst | quit frame |
|---|---|---|---|
| 1 | sims=7 ms=20109 | 6381 plans 13101 ms | 21.9 s |
| 2 | no line | none | none seen |
| 3 | sims=6 ms=15421 | 3765 plans 10502 ms | 18.2 s |
| 4 | sims=1 ms=15 | none | none seen |
| 5 | no line | none | none seen (a 23.8 s frame after it is in the load, unattributed) |

Verified: the quit freeze is the teardown placement search (`Route_PlanFromPoint` burst, time in quitsimreset `ms`). The `ms` jumps in single steps (sims 2 to 4: +14.6 s; sims 5 to 7: +31 ms), so a few Sims with a failing search decide it, not the count. Full 63 s not reproduced; inferred: more plan cost per call under load (42860 ms for 3787 plans with compiles running, 13101 ms for 6381 here).
Not shown: that the fix removes it (no on arm yet). Next: `quit-freeze-measure-ea-rerun1-1229` (on arm first, then off arm; about 45 min).

## Freeze runs
- EA, released v0.3.7, `v037-plain-smoke-bp-ea` (Baseline-BP-Spring), worktree `dryrun-memo-sig-1228`, ts3native.log: `sync burst frame: t=156414953, 3787 plans 42860 ms`, 3695 of the plans in `Route_PlanFromPoint` under `RouteBackoffHook` (STATUS.md says 63 s frame).
- Same chain, `v037-plain-smoke-sv-ea`: `sync burst frame: t=160384062, 2392 plans 9066 ms`.
- Steam (Alienware, not on this machine): 73.4 s once, Bridgeport, 12635 plans (STATUS history); docs/12389: 2.0 to 73.7 s at equal settings. The quit-stall-1228 captures are not here.

## The run that did not freeze
`quit-sim-reset-ea-off` has the same save, `-disablestoryprogression`, 120 s ultra, save, reload as the EA smoke. No `sync burst frame` line; `quitsimreset: state=7 sims=1 skipped=0 ... why=off`. The ON arm had `sims=5`. So the number of Sims reset at teardown differed (1 vs 5) [observed]; that this or the placement search of one of them decides the freeze is [inferred].
Differences left (none shown to matter): fixes package (branch build vs released), StallWatch ini keys, machine load (the freeze run had compiles running).
