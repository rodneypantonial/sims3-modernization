# fev-join-1228 (bugfix/fev-join-1228, worktree C:\ts3wt\fev-join-1228)

Join of eef542f1b (fevnpc hook frame) + 554c88143 (stagewait) + ec375cde9 (stagelive preload). Only PLAN.md conflicted (both lines kept).

## Done
- 4144ac94d: no NPC bring while CheckYieldingContext reads true (not Tried); a shown held stage is withdrawn on look-away, so hidden
  bodies are given back; smoke load-look requires `fevnpc: brought=N`; source rules in tools/selftest/farevents.
- Smoke queue far-events-npcparty-smoke-ea169.json: third job sv-fevnpc-load-look-ec-ea169 (repro far-events-npcparty-ec-ea169-sv, eventcrowd ON).
- Throws were already visible: FevFail writes `farevents: ... threw X MISSING` to ts3native.log, both smoke jobs forbid it; only a regex case added.
- 1.67 and 1.69 ts3fixes compile (build/j167, build/j169, not registered).
- FvcRoad stall fix (07a1ba6e93 / e08443b925): commits are NOT in this lane nor in 714dbb0b0 by ancestry; its code (FarRoadAsk in
  EventCrowd.cs) IS in merge/clouding-release-1228 @714dbb0b0 and NOT in this lane. Relevant because the new job runs eventcrowd ON.

## Done 2026-12-28 (finish)
- Open steps 1-3 done: packages `ts3fixes|ts3agent.package.fev-join-1228-ea169`, smoke repinned (dry run ok), eventcrowd job moved to `far-events-npcparty-ec-smoke-ea169.json` (merged release build only), PLAN.md, ledger, docs/1064.
- Open: gate (rows66 `fevnpc85`, starter shift 85), game runs. Steam queue stays with the Alienware.
