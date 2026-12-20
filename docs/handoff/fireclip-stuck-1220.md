# fireclip household "stuck in Fire!!!" root cause and fix, 2026-12-20

Branch bugfix/fireclip-stuck-1220 from feature/save-stack-g3-1220 @b2125439b7. Run read: v036rc4-fire-1220 (rc4b-steam167, 5 rounds per arm).

## Cause
- [verified, decompiled] ReactToFire.DoHumanReactions walks EA's plan, then calls TryToExtinguishFire; only brave / active firefighter / daredevil / immune / oddly powerful Sims (or a protected one) push the put-out. Every other Sim plays RunPanicAnimation (Enter, Panic, DoLoop) at the end of the walk, standing until the fire's reaction broadcast lets go (FireExit cancels ReactToFire) or the fire is out. That standing is the "Fire!!!" the sampler calls stuck.
- [verified, run log] The single sampled household Sim stood in Fire!!! in OFF #3, #4 and ON #1, #3, #5. react repairs per ON round: #1 +2, #2 +1, #3 +1, #4 0, #5 +1: every ON round that stood was a round with a repair, the one round without a repair (#4) did not stand. OFF rounds counted would 11/5/5/14 (EA's plan failed there; EA's own plan success also ends in the panic loop, hence the OFF stands).
- [verified, code] FcrRepair planned 1.5-3 m from the nearest fire tile, TOWARD it (EA's own aim) inside the room whose entry burns, so a non-extinguishing Sim was walked into the burning room and left panicking there: standing, closer to the fire than before. No repeated repair loop is needed: one repair gives one panic loop. [inferred] a re-push after the loop ends (FireReaction while still in the broadcast radius) repeats it; per-Sim count not in the old logs.
- Not the cause [verified, code]: locked door / level (planner refuses those; the failure is the ring, not the door); 8 s sampling only shows the loop, it does not create it. RemoveFire half never acted (cases 0): no fault found, no change.
- Lala's death (OFF round 3): the logs name no cause (no burn line names her); not pursued.

## Fix (FireClip.cs FcrRepair, FireClipCore.FleeMin / FleeOk)
- Sim who goes on to put the fire out (FcrPutsOut): old ring plan, unchanged (EA's own reaction).
- Any other Sim: a flee plan 'min'..'min'+6 m from the fire (AwayFromObject), min = broadcast radius + 1 m (clamped 4-16 m). Accepted only if not on a burning tile and not closer to the fire than the Sim stands; else the Sim stays (plan to its own spot, never a step toward the fire). The reaction ends beyond the radius, the Sim goes on with autonomy.
- No teleport, no fake, no save data, no cancel of a player action (Fire!!! is EA's autonomous reaction); the plan is a normal route; no object of ours on a sleeping frame. Same switches (fireclip / firecliphh), unchanged defaults.
- Counters (hand-claimed 7980-7982, registry.ts refused: maintainer blocks full; docs/registry.md row updated, merger to confirm): [7980] flee, [7981] ring, [7982] stay; [7977] repaired = flee + ring, [7979] kept. Log lines (fireclip: prefix, FireClipCheck "last:"): "react: flee to (x,z), N m from the fire (was M, min K)", "react: ring to", "react: no flee place, stays".

## Tests
Offline: fireclip 41/41 (new FleeMin/FleeOk checks incl. controls), firecount, firedoorkeep, fireleftover, firenre, reachassist 123/123, hookbodies PASS, savehold, savestacka/b/glue/map, waitinglocals. build-fixes: refs-resolve-check 0 unresolved. NOT run: selftest-all, gate, game.

## Live test must show
FireClipCheck result: react plans repaired > 0 with flee > 0; per round, a household non-brave Sim ends beyond min m from the fire and is NOT in Fire!!! for two samples; Brave Sim still gets ring + Extinguish; stay is rare. Distance of each sample from the fire tile (add to sim_where) is the metric, not "Fire!!!" alone.

## Risks
- Flee place may be outside / another level; fine for a panic reaction, but a Sim fleeing through a burning corridor is decided by the planner (fire footprints), not by us.
- Broadcast radius read from the live FireSource (BroadcastRadius()); if 0, min 4 m.
- [inferred] panic loop ends at the radius; if EA's FireExit does not fire for a Sim already in the loop at a safe place it still stands, but away from the fire.
