# Re-cloud detach, review fixes 6 and 5 (base e42e022649). Not run in game, no gate, no build registered

## Fix 6 (commit 456c06fa27)
- Agent command `recloud_gap {lot, action: destroy|snap|check}` (ControlHandlers.cs). Repro only; household or unknown lot refused. `destroy` acts only
  while the re-cloud slice for the lot has `GapIds` (reflection on ts3fixes), picks an unparented, childless, sellable object of the commit's ids.
- Repro `recloud-gap-destroy-sv`, job `recloud-gap-destroy-sv-ea-1231` in queues/recloud-gap-detach-1231-ea.json. No gap or switch off = HOLLOW.
  Destroy, save `Recloud-GapDestroy` (flush cancels), snapshot, second take-out, page-in, check (dead, doubled, orphan, lost, extra, destroyed stays gone).
- Both jobs: log regexes now start `^ts3fixes: ` (job 1 as written could never have passed), timeoutMin 55, dialog windows 900 s.
- `build-agent.ts` compiles against assemblies-ea169 (one CS0184 warning, line 1503, not new). Dry-run: only the 4 `<build>` pin FAILs per job.
- test-audit `--at write`: waivers for dead-switch and count-zero added at file level; not re-run after moving them there.

## Fix 5
tools/selftest/recloud/gap.ts + GapStub.cs: object alive but off the lot, kept item still / moved, no second timer capture after a gap, capture without
a gap, timer release on cancel, next try after a cancel. gap test alone: 30/30 mutants caught.
Not covered: the real `CiReattach` (stubbed), a real alarm coming due (frozen timers are stubbed), the in-play trigger's own cooldown code.

## Before the game run
Build ts3native, ts3fixes and an ts3agent package from this branch, replace `<build>` in both jobs, re-run dry-run and test-audit.
Scratch files left in C:\ts3wt (detach-t-*); delete by hand.

recloud/run.ts with a 300 s cap: rc=124 (killed in mutant 72; gap section 30/30 and mutants 1-71 passed, the rest not reached). Run it without the cap before the fold.
