# Far vacant lots wrongly refused (2026-12-31, branch `bugfix/lot-refusals-1231`, NOT RUN in game)

Evidence: four visit home jobs of 12-31, 149 refusal lines: Sim on the lot or heading there 14, check ran out of time 15.

## A. Unseen NPC standing on the lot: nothing built here
`feature/clouded-visited-lots-1228` (on `dev`, tip 72f9b9a7d7) already answers it: `kCloudedVisitorClear`, `VcAsk` in
`RtNpcHold` (`if (!x.Hh && r == "on the lot" && m.Clear && VcAsk(...) != null)`). Commits from 9bad6c3b08 to 3dbbcfb701
(with Lenovo's packages S and M) plus later fixes. `bugfix/othersims-tie-1230` has no `VcAsk`.
- Not separable: a trial merge (`git merge-tree`) conflicts in `CloudedBorn.cs`, `CloudedRecloudTrigger.cs`, `StrayCap.cs`,
  `played.cpp`, `queue.ts`; the mechanism spans `CloudedVisitorClear*.cs`, desim bed records and the move-out paths.
- Only listed Sim types leave; the others still hold the lot.
- Untested in game per `docs/handoff/clouded-visited-lots-1228.md` on that branch (switch OFF there).

## B. "the Sim check ran out of time"
The pre-check resumes its scan (`kRtMore`), with positions and routes read at the first slice and Sims already asked not
asked again. A resumed commit could miss a Sim that moved or set off between slices, so the commit is not resumed.
Instead it stays one step with a longer ceiling: `kCloudedWholeCheck` (`cloudedwholecheck`, ON), 50 ms instead of 8
(`CloudedSlicedCore.CommitMs`; also the NPC cancel's check). Still a refusal past 50 ms.
Risk (inferred): up to 50 ms hitch once per re-cloud attempt. 50 is not measured; whether it covers the failing towns is unknown.

## C. "keep set refused"
The line now ends `gate=<switch|native|household-unknown|household-lot|exempt-sim|kinds>`. No repro matched the text.

## D. Route cross with the trigger off
`RtCrossOn` needs `RecloudOn()`, not `RtOn()`: with `cloudedrecloudauto` off (or harness `recloud-auto: off`) game-started
ops and `recloud:` ops keep the crossing rule. Non-trigger ops take their own scan (`RtFeedScan`, `RtCrossesOp`); a Sim
missing from it holds. Shipped switches: no change.

## Left
In-game proof of B and D; time of one commit check in a large town.
