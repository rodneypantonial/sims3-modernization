# quit-freeze-repro-1228: what triggers the world-quit freeze (not found)

No repro or queue written. No game run, no build.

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
