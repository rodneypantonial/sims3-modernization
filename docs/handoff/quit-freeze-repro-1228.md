# quit-freeze-repro-1228: what triggers the world-quit freeze (not found)

State 2026-12-29 10:40 PHT: repro and queue `quit-freeze-measure-ea` written, EA agent built (5606396dd), NOT RUN in game. Pre-mortem and static review: docs/12389.

Gate slot quitfreeze94 (base 4d036ac19, head 8bd81a3b99): selftest and build+queues PASS, only `docs` failed (design doc, PLAN.md, fix-ledger.jsonl untouched). This commit adds all three.
Left to do, nothing of it started:
1. Push the branch to `dev` (fast-forward); the gate checks that the head is on dev.
2. New slot quitfreeze95: copy of quitfreeze94.json with the new name and `sha`, same base.
3. After gate exit 0 and with a quiet machine: `arm70.sh quitfreeze95 quit-freeze-repro-1228 chain93-quitfreeze - quit-freeze-measure-ea.json`.

## Freeze runs
- EA, released v0.3.7, `v037-plain-smoke-bp-ea` (Baseline-BP-Spring), worktree `dryrun-memo-sig-1228`, ts3native.log: `sync burst frame: t=156414953, 3787 plans 42860 ms`, 3695 of the plans in `Route_PlanFromPoint` under `RouteBackoffHook` (STATUS.md says 63 s frame).
- Same chain, `v037-plain-smoke-sv-ea`: `sync burst frame: t=160384062, 2392 plans 9066 ms`.
- Steam (Alienware, not on this machine): 73.4 s once, Bridgeport, 12635 plans (STATUS history); docs/12389: 2.0 to 73.7 s at equal settings. The quit-stall-1228 captures are not here.

## The run that did not freeze
`quit-sim-reset-ea-off` has the same save, `-disablestoryprogression`, 120 s ultra, save, reload as the EA smoke. No `sync burst frame` line; `quitsimreset: state=7 sims=1 skipped=0 ... why=off`. The ON arm had `sims=5`. So the number of Sims reset at teardown differed (1 vs 5) [observed]; that this or the placement search of one of them decides the freeze is [inferred].
Differences left (none shown to matter): fixes package (branch build vs released), StallWatch ini keys, machine load (the freeze run had compiles running).

## Next: one measuring job (about 15 min game time)
Repro `quit-freeze-measure-ea`: `patches quitsimreset=false`, then 5 times (ultra 120 s, save_game scratch name, load_save reload) in one process, on the quit-sim-reset-ea-off pins. Read per quit: the `quitsimreset ... final` sims count and any `sync burst frame`. It gives the freeze rate and whether it follows the sims count.
Then the two-arm queue: off arm `logRequire` `^sync burst frame: t=\d+, \d+ plans ([5-9]\d{3}|\d{5,}) ms` (miss = HOLLOW, see `expectFailSeen` in queue.ts), on arm `logForbid` the same regex plus `skipped=[1-9]`.
