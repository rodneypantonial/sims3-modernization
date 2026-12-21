# Handoff gap2-faraway15-1221 (2026-12-21, EA laptop)

WIP, not proven: no completed selftest, no gate, nothing pushed, no chain, no PR #3 post.

Rerun14 HOLLOW at 13:42:01 in a recloud_free step. Verified in code: the refusal comes from the agent test command `situation_clear`
(SituationClearHandlers.cs: `lot.Household == null`), not from ts3fixes. The lot it refuses is the lot of the blocking NPC's situation,
not the home. The text "unknown scope" there means only "no household on the lot". The command ends VisitSituation only.
Inferred: the blocker is a GoHereWithSituation on a community lot, as in the 12-19 line in the recloud-free.ts self-check.
The rerun14 situation type and `found` were NOT read (log-lines.ts hourly limit).

Change: recloud-free.ts cancels the queue of the routing non-household NPC (2x per home), then rotates. Only when `found` is 0 and
the only refusal is "lot: unknown scope (no household)". recloud-free.ts --self-check OK. Queue clouding-gap2-rerun15-faraway-1221
(same pins as rerun14, gateWaived), dry run printed its plan.

Next:
1. `node tools/harness/log-lines.ts --job gap2-far-away --match "recloud_free blocked"`: if rerun14 has found >= 1, this change does
   not fire and the condition must change first.
2. Same tool, `--match "lot-limit:"`: rerun14 ALSO failed on one never-allowed `lot-limit:` line (not needed-load). Cause unknown, not
   covered by this change, and it can fail rerun15 again. RtCrossesOp (7689d3859) was aimed at one such line in rerun13.
3. One `node tools/selftest-all.ts --max-hours 3` on the final tree, 0 FAIL. The earlier run was stopped before any result.
4. Push to dev with notes, chain from the main checkout --after gapa2-lights11-1221 (or the cancel-first-rerun3 chain if it exists
   by then; only its worktree bugfix/cancel-first-rerun3-1221 was seen), propagate.ts add, PR #3 post.

Base: d5f6ff605 (three commits after 32be3f68f, not on dev when checked).
