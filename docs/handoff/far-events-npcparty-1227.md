# Far events F3 (NPC party) handoff 12-27 (2)

Branch `feature/far-events-npcparty-1227`: first agent's adapter committed as is (536eec07fc), core part 3 merged (7b96cdc855,
d85a131398), then the compile fix. Compiles. `tools/selftest/farevents` ok, with 5 lane source rules. Switches off. Nothing run in game.
selftest-all not run. No background runs alive.

## Done
- `using Sims3.Gameplay;` (compile fix).
- Removed the "lot not yet shown" refusal in `FevNpcBring`, so `Resume` may be called before the reveal (core part 4). Callers
  are the view only (`Viewed` flag).

## Core part 4: what to connect (no part 4 commit or diff existed when this was written)
- View callback for a loaded lot and forced loads counted as viewed: nothing expected in the adapter (it reads `FevFlags.Viewed`).
- `Resume` before the reveal: the adapter calls `BringNpcGuests` as a queued `OneShotFunction`, so it still runs a sim step later.
  If it must be inside the reveal tick, call `sFnBring` directly in `FevNpcBring` (mind yields).
- After merging: recompile; check `FevAdapter` has no new abstract member.

## Next
1. Repro (not written). Test op in this lane's file, called by `reflect_call`: `FevNpcPartyTest("start"|"state"|"look"|"away")`.
   start: `NpcParty.StartNpcParty(SimClock.Add(SimClock.CurrentTime(), TimeUnit.Hours, h), OutfitCategories.Everyday,
   PartyType.NpcParty)`, repeat after `Exit()` until the party lot is clouded (`CbIndex >= 0`); refuse when `!FevOn`.
   state: phase, `FevStatus()`, guests with a body on the lot, `sNpcParty` child type, counters 9503-9508.
   Queue prefix: repro `far-eventcrowd-sv` (new Sunset Valley with clouding switches and second-pass feed).
   Arms: unseen to end (ended=1, built 0); viewed before start (live); viewed midway (guests appear, counter 9504 = 1).
2. Queue `tools/harness/queues/`: first a short smoke job (core works, switches read back: op `farevents-status` through
   `Liveness.cs`), then the arms. `"gateBranch"`, `regexCases`, dry-run. Estimate 40-50 min [inferred].
3. `builds.ts register` `ts3fixes.far-events-npcparty-1227`, docs index line, refs-resolve, docs-code, live-map, selftest-all.
4. `node tools/harness/run-mutants.ts mods/ts3fixes/src/FarEventNpcParty.cs --dry` printed `FAIL: 0 scripts selected` after its
   compile gate; check which check the mutation run would use.

## Risks (unproven)
`BringNpcGuests` from `PartyStartingSoon`; over 20 guests: the core builds 20, then the adapter refuses the bring entirely;
a host with a body elsewhere withdraws the event (`lead-elsewhere`).

Stray `C:/ts3wt/f3-build.log` may be deleted.
