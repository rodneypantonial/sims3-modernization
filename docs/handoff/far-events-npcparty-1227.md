# Far events F3 (NPC party) handoff 12-27 (4)

Branch `feature/far-events-npcparty-1227`, core part 4 merged. Compiles, farevents selftest ok.
Switches off. Nothing run in game. selftest-all not run. No background runs alive.

## Done this round
- Hold now stops EA (`FarEventNpcParty.cs`): `Hold` marks the party, `FevNpcDefer` (hooks on `DisplayInvitation.DoDisplayInvitation`,
  `PartyStartingSoon.DoPartyStartingSoon` / `DoNpcInvitationPhoneCall`) re-arms EA's own alarm 10 sim minutes later.
  Runtime only: the save holds EA's callback, name and owner, so removing the mod leaves a normal party. After a load the
  core's scan and 2 s sweep hold again. Not held: started parties, guests pending, a household / selected / unknown-scope
  Sim invited. The pulse alarm still ends a party at its end time (verified in decompiled NpcParty.Pulse).
- Test op `Ts3Fixes.Fixes.FevNpcPartyTest("start <hours>"|"state"|"look"|"away")`, counter 9510 = +7 stage put off.

## Build (not registered)
`TS3_REF_DIR=<main>/game-copy/assemblies node tools/setup/build-fixes.ts --on kFarEvents,kFarEvNpcParty --tag farevents-npcparty`
`build/ts3fixes-on-kFarEvents-kFarEvNpcParty.package` sha256 002cba569e7e1be2a36c811b2297bb011f76f7f5f14d0eecab94ec7d32fee42a

## Next
1. Queue (none written). Repro in tools/harness/repros.json: prefix of `far-eventcrowd-sv` steps 0-6 and 12-13 (menu, new
   Sunset Valley, household autonomy off, clock). Then `patches` / switch read-back, `reflect_call`
   `Ts3Fixes.Fixes.FevNpcPartyTest`:
   - smoke: `start 3`, `away`, `state` must match `party=1 .*phase=Held .*errors=0 .*adapters=1 held=[1-9]`.
   - unseen vs live: `start 3`, `away`, ultra past start: unseen `deferred=[1-9].*brought=0`, then past end `party=0 .*ended=[1-9]`;
     live arm = `look` before start.
   - viewed midway: `away` past start, `look`, `state` `brought=[1-9] .*onlot=[1-9]`.
   Missing party must FAIL (`start` returns FAIL text; use mustMatch `^npcparty `). `"gateBranch"`, `regexCases`, dry-run.
   No mid-build save step. Estimated 40-50 min [inferred].
2. Register `ts3fixes.far-events-npcparty-1227` (`tools/builds.ts register --lineage far-events-npcparty-1227`), registry
   counters 9503-9510, docs/index.md line, PLAN.md, fix ledger. docs/1064 F3 status belongs to the core lane for now.
3. Mutants dry run: `node tools/harness/run-mutants.ts mods/ts3fixes/src/FarEventNpcParty.cs --check "node tools/selftest/farevents/run.ts" --dry`
   (new lines for Hold / defer were not run through it; FarEventNpcParty.cs has no unit test of behaviour).
4. `node tools/static/refs-resolve-check.ts`: needs game files by path (`<main>/game-copy`), check its options.
5. gate-check, selftest-all.

## Notes
- Household parties: core `FevHh` + the guest check in `Hold`.
- Resume releases the mark; EA goes on within 10 sim minutes.
- Stray `C:/ts3wt/f3-build.log`, `C:/ts3wt/f3-edit.py` left (delete blocked by hook).

## Open: core part 6 (NOT merged)
`feature/far-events-core-1227` @56bd5f58f0 (review running). Merge, recompile, repin. Then:
- Hold contract (docs/1064): true only if EA cannot start, advance or END the event, also after save/load, until Resume or End;
  false writes nothing; repeat-safe. F3 gap: the pulse alarm can still end a held party at its end time (`NpcParty.Pulse`,
  nobody arrived), and in `WaitForSelectableGuestToArrive` a selectable Sim entering the lot advances it. Fix: hook Pulse
  while held, or agree the exception with the core lane.
- Pass `r.Key` as the optional third argument of `FevClaim` / `FevHoldLot`. Smoke job forbids `HOLD-FAILED`.

## Mutant dry run (this head)
5 killed, 5 survived: `held stage runs`, `a shown lot stays held` and the other new Hold / Resume lines. The farevents
selftest has no rule for them yet: add source rules in `tools/selftest/farevents/run.ts`.
`check-live-map` not run (no `tools/check-live-map.ts`; find its path). check-docs-code ok.
