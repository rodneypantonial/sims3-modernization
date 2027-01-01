# npc-trip-queues-0101: game tests for the returned NPC trips

Branch `test/npc-trip-queues-0101`, from `feature/npc-trip-resume-0101` at 25429e5ae5. EA 1.69. No job has run in game.

Two queues in `tools/harness/queues/drafts` (`.json.draft`, so queue.ts and the gate skip them). `FILL` marks a pin of the joined build, which does not exist yet.

| queue | job | proves | timeoutMin |
|---|---|---|---|
| npc-trip-0101-ea | npctrip-visit | a cancelled plain visit is given back and the Sim arrives (first smoke) | 98 |
| | npctrip-guest | the same for a household party guest, with a switch-off control | 100 |
| | npctrip-save | a pending trip survives save and reload, same Sim | 118 |
| npc-visitor-service-0101-ea | npctrip-osvisitor | burglar and repo man are settled and the far lot goes out, one each | 86 |
| | npctrip-service-1 | maid, repairman and pizza carrier leave a far lot, household orders still bring a worker | 116 |

`timeoutMin` is the sum of all allowed waits plus 20. It is a limit, not a measured run time. Total 518 minutes (316 and 202).

FAIL: a step that checks the fix's own result (resume result, arrival, settled, clouded, left, worker arrived). HOLLOW: the test was not set up or triggered.

Another agent is changing the mod so a refused push is retried instead of lost, so its log lines will change. The regexes on existing lines are unchanged here. Check them against the new lines before pinning.

## The save job

No `kept` line for the Sim, or a trip that ended before the save: HOLLOW. `saved n=0 unsaved n=1` (row refused), no `restored` line, `dropped n` above 0, or `refused` / `dropped` instead of `resumed`: FAIL. `saved` and `restored` lines hold counts, not Sim ids. The same Sim is proven by order: `kept sim=X`, no end line for X, `saved`, `restored`, then `resumed sim=X` with no new `kept sim=X` in between. Only the row can give that trip back.

The trigger is switched off right after the cancel, so the trip stays pending for up to 60 s. A save that comes later than that reads HOLLOW. The game is paused from before the save until after the reload, which stops the trip clock.

## At pin time

1. Build the joined set for EA 1.69, with the agent package rebuilt from the same tree, and register it.
2. Fill every `FILL`, move the two files to `tools/harness/queues` without `.draft`, and remove their line in `drafts/README.md`.
3. Run `queue.ts <file> --dry-run`. Run `npc-trip-0101-ea` first.

## Notes

- The entries have no generator in the repo: `repros.json` is the only source. The draft script outside the repo (`make_drafts.py`) is out of date.
- No job needs a stored save. `npctrip-save-sv` writes and loads its own scratch save `NpcTripSave0101`.
- Audit output that stays: `repro-sim-wait` (the walk is the thing tested).
- [inferred] The library is loaded again soon after the reload. If it is still clouded, the push may be refused and the job FAILs with the `refused` line.
