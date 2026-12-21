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

## Agent 2 (2026-12-21 22:36, context cap): static checks only, no code change
Replaces the open points above:
- The rerun14 logs are NOT in the main probe-out/queue. log-lines.ts without `--dir` reads 0 files there, and that is not "0 lines".
  One combined query from the main checkout (30 calls per hour shared by all agents, limit was still full; first slot about 22:42):
  `node tools/harness/log-lines.ts --dir .claude/worktrees/gap2-faraway14-1221/probe-out/queue --job gap2-far-away --match "recloud_free (blocked|cleared|transient|tied)|lot-limit:|recloud retries="`
  It answers both open causes: `found` and `listed_types` of the blocker, and the kind, lot and ms of the lot-limit line.
- Still unknown: both rerun14 causes. The GoHereWithSituation blocker stays inferred.
- Verified: HEAD contains 7689d3859, 32be3f68f and d5f6ff605. rerun14 and rerun15 pin ts3fixes.package.gap2-faraway14-1221-ea169,
  registered by the faraway14 lane as the build of 7689d3859. The pinReason text still names rerun7b (old text, not the pin).
- Verified in code: the forbidden regex also matches `load` (over 15 s of live page-in, CloudedSliced.cs SpiStep), `take-out`,
  `play-load` and `queued-take-out` (60 s of "in flight" answers, CloudedRecloud.cs RcStep). Read the kind before choosing a fix:
  `queued-take-out`: read the `recloud route-cancel` / `refused` lines of that lot next.
  `load`: compare gapb-liveness-farwake4-1220.md (noise) and gap2-rerun7-1220.md (our bug); rerun14 was marked noise high.
- Verified in code: DhKeeps refuses while a situation names the Sim and its route is near. The queue cancel can end the route, it does
  not end the situation, which may push a new route. Only a game run can prove it.
- Gate: base 32be3f68f is an ancestor and has a gate note (refs/notes/gates). d5f6ff605 has none. The branch has no PLAN.md line and
  no fix-ledger line for this fix yet; gate check 3 wants both.
- The selftest scope guard refused `gate-check.ts --run-mutants tools/harness/recloud-free.ts` for this agent type. Not run.
  The two new `// mutant:` lines have no record: ts3-merger on a fold branch, or Rodney decides.
- recloud-free.ts --self-check OK. Not done: selftest-all, gate, push, chain, propagate, PR #3 post.
- Chains seen 22:30: gapa2-timestatue7-rerun7-1221 (pid 25112), then gapa2-lights11-1221 (pid 29684). Check track.ts again.
- Plain `git fetch dev` says "Repository not found": use the credential helper form.
