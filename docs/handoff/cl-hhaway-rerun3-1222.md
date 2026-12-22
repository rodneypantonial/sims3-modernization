# Handoff: hhaway rerun3 (hs only), 2026-12-22

- Chain hhaway-rerun2b: queue status 6 PASS, hs FAIL (soft, hollow count). No FAIL lot, no census loss.
- hs: 13 of 15 required lots re-clouded. `0xE56F003C72E302C0` and `0xE56F003D39938230` refused twice with "a Sim is on the lot".
- Cause: with unloaddesim on, `RecloudDecide` lifts that rule unless the household walk reaches the lot (`RcFactsBody`, `DesimClear`). Verified for D39938230: rerun1 logged `recloud refers ... house-walk=complete via=Diner`. Inferred from the code for C72E302C0.
- Fix: `tools/harness/clouded-sweep.ts` counts it as by design after the retry, only when `Ts3Fixes.Fixes.UdOn` reads True. The live read is not proven yet: if the reflect call fails, the lot stays a transient refusal and the job goes hollow again.
- `verdict.ts` disagrees with the queue on two PASS jobs, not triaged: mh reads HOLLOW (cause not found), mv reads MISMATCH (lot `0x08F3004CBB58CD90`, `state=differs n=4`, MagicGnomeBase.mCanKick x2 and more; census 235/235 equal).

## Next
1. When the clouding fold's selftest and gate are done: `node tools/selftest-all.ts` and the gate on this branch.
2. Run `tools/harness/queues/clouded-sweep-venues-hhaway-rerun3-1222.json` (one job, package 1220b, no build). Give the path relative to the worktree; an absolute path made propagate.ts double it.
3. Triage the mv state difference and the mh verdict.
4. `propagate.ts add` for this fix has not been run.
- The rerun3 queue leaves out the regexCases sample of the `[/]Users[/]` forbid rule (the pre-commit hook refuses its sample path); the rule itself is unchanged.
