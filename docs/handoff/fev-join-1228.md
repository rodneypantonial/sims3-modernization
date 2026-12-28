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

## Open (do in this order)
1. Build EA 1.69 ts3fixes (TS3_REF_DIR=game-copy/assemblies-ea169, --on kFarEvents,kFarEvNpcParty) and agent; refs-resolve-check against
   ea169 (the build's own check used game-copy/assemblies). Copy to game-copy/*.fev-join-1228-ea169, register rows (branch, commit, lineage farevnpc-ea169).
2. Repin the smoke queue (fixesPackage, agentPackage, gateBranch = bugfix/fev-join-1228, note), dry-run to exit 0. Until then DO NOT RUN:
   it pins the old -g package, which never logs `fevnpc: brought=`.
3. PLAN.md line, fix-ledger.jsonl rows, docs/1064 pre-mortem + static review for the two fixes and the join.
4. Row for C:\ts3wt\_selftest-logs\rows66.txt. Steam queue stays with the Alienware.
