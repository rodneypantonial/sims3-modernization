# Forced repros for the three HOLLOW clouding jobs: causes found, repros NOT written yet (2026-12-19)

Branch `test/clouding-gap-forced-1219`, from `bugfix/clouding-gap-rerun-1219` @fa0acbd6a. Claimed on PR #3. This branch holds only this file: the agent ran out of context after the cause search. No repro, queue, agent command or build exists yet, and no dry run was made. Corrects two causes in `clouding-gap-rerun-1219.md`.

Logs: chain worktree `clouding-gap-lenovo`, `probe-out/queue/clouding-gap-lenovo-1219-2026-12-19-gap2-*-ts3native.log`.

## Causes

**claims-tied.** The claim did exist; the earlier triage was wrong. [verified: log]
- `armed: tied Erin Kennedy lot=0x6C11001CBF267060 why=romance`, then `recloud refused lot=0x6C11001CBF267060: a role, situation or service refers to the lot`. The unload never reached the tie rule, so `romance:0` is the kept-lot counter, not a missing claim.
- Just before: `desimrefs: kept sim=Erin Kennedy situation=VisitSituation lot=0x6C11001CBF267060 home=0`, and the same for resident Jamie Jolina (`home=1`). Erin was a visitor there. [inferred] this VisitSituation is the reference that refused the lot; `RcFacts` was not read.

**festival.** [verified: log, CloudedRecloud.cs `RcRouteClear`, DesimRefs.cs `DhKeeps`]
- `desimrefs: kept sim=Xander Clavell situation=NpcParty lot=0x6C11001CBE300EE0 home=1`: he belongs to an NPC party at his home. He routed `near` the festival lot, not to it. `DhKeeps` never cancels such a Sim, so the lot answers `(retry)`; unchanged for 97 s.

**far-away.** [verified: repros.json, FarReproChecks.cs `FnrAwayCount`]
- Repro `far-away-sv` sets `cloudedrecloudauto` and `cloudedrecloudhomes` to false and has no step that unloads an NPC home. `FnrAwayCount` counts only removed NPCs whose home is out, so nothing in the repro makes it rise.
- Step 15 (`away-arm`) accepts `takes=0`, so the job fails one step later instead of reporting HOLLOW.

## Design of the three repros

1. **Agent command `situation_clear` (new, ts3agent; none was found in a grep of the handlers).** Args `lot` (0x id) or `festival: true`, and `types` (`NpcParty`, `VisitSituation`). It ends matching running situations through EA's own exit. Refuse the whole situation if any member or its lot is household, selected or of unknown scope: no partial clear. Answer: `ended=N refused_player=N left=N` plus type and Sim names. Ending an NpcParty can send guests walking, so poll `left=0` before the re-cloud.
2. **festival:** before each of the three `recloud-kind:festival` steps (14, 21, 26), clear situations of NPCs routing at the festival lot and poll. Proof: `recloud out lot=` for that lot. Still refused = HOLLOW.
3. **claims-tied:** after step 17 (`farnpc`), run `situation_clear` on that lot, then `tied-arm`. Proof: step 20's `romance:[1-9]`. Accept only a refusal that names the tie; `a role, situation or service` = HOLLOW. The control half (steps 21-23) must still take the same Sim.
4. **far-away:** after step 14, repeat `farnpc` + `recloud-npc` (as `far-claims-tied-sv` steps 24-25) for three homes, with `situation_clear` first. Then require `takes` + `claims` >= 3 in step 15, else HOLLOW. Homes must be out at steps 16-26. The log of this run shows that home re-clouds can also be refused for `keep <Sim>`, so pick again on a refusal.

Every changed `mustMatch` needs a matching and a non-matching line from the logs above.

## Next agent

- Link `game-copy` in this worktree (not done). Read `RcFacts` for what sets the role/situation fact before writing item 1.
- Build the agent for EA 1.69 (`TS3_REF_DIR` on EA), register it, and pin it in the queue. The fixes package and asi stay `rc1219d-fold-1219-ea169`.
- One queue: destroy-gate and owned-hold from `clouding-gap-lenovo-rerun1-1219.json` plus the three repros; preflight and `--dry-run`.
- Gate: no `gateWaived`. selftest-all 0 FAIL on the final tree, and the mutation records the first run had waived (not recorded here).
