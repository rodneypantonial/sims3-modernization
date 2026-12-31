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
Instead it stays one step, and gets more time only after time-outs (branch `bugfix/whole-check-budget-1231`; replaces
the flat 50 ms of b1b7ed0d77): `kCloudedWholeCheck` (`cloudedwholecheck`, ON). Per lot 8 ms for the first two tries, then
16, 32, 50 ms (`CloudedSlicedCore.CommitMs`, `RtWhole`; also the NPC cancel's check). The count is dropped when the trigger
takes the lot out or a world loads. Outside live play (build/buy, CAS, Edit Town, paused) always 8 ms.

Not taken: comparing per-Sim stamps from the pre-check. No cheap value was found that proves a Sim's route, queue and
posture unchanged; reading them is the work to be saved, and a missed change takes a lot from under a Sim.

Log, at most one line per 10 s, on a time-out or a check over 8 ms:
`recloud-auto: sim check lot=0x... us=N limit-us=N sims=done/total [timeout]`.

Risk (inferred): a lot that needs more than 8 ms gets hitches of up to 16-50 ms on its later tries, until it is out; a lot
that needs more than 50 ms is still refused. One attempt can run the check up to three times (before the cancel, before
the clear, after the walk). No time is measured yet.

## C. "keep set refused"
The line now ends `gate=<switch|native|household-unknown|household-lot|exempt-sim|kinds>`. No repro matched the text.

## D. Route cross with the trigger off
`RtCrossOn` needs `RecloudOn()`, not `RtOn()`: with `cloudedrecloudauto` off (or harness `recloud-auto: off`) game-started
ops and `recloud:` ops keep the crossing rule. Non-trigger ops take their own scan (`RtFeedScan`, `RtCrossesOp`); a Sim
missing from it holds. Shipped switches: no change.

## Left
In-game proof of B and D; time of one commit check in a large town.
