# Far events F3 (NPC party) handoff 12-27 (5)

Branch `feature/far-events-npcparty-1227`, core 1bd9e104d6 merged. Switches off. Nothing run in game. No background runs alive.

## Done this round
- Merge of core 1bd9e104d6 (clean). Compiles; farevents selftest ok; check-live-map ok.
- `Hold` returns false in `WaitForSelectableGuestToArrive`: that stage has no alarm to put off, its listener advanced a held party.
- Source rules (text rules, not behaviour tests) for the unkilled mutant lines in `tools/selftest/farevents/run.ts`. The mutant
  runner was not run since (the selftest scope hook leaves mutants to the merger).
- Package built, NOT registered: `build/ts3fixes-on-kFarEvents-kFarEvNpcParty.package`
  sha256 d1c5d6bc38223c2ec424c7ec730305ff9cc368803ec2e38724fa6a2ae39eadd2
  (`TS3_REF_DIR=<main>/game-copy/assemblies node tools/setup/build-fixes.ts --on kFarEvents,kFarEvNpcParty --tag farevents-npcparty`)

## Open, in order
1. Hold gaps (EA code `game-copy/decompiled/Sims3GameplaySystems`):
   - Pulse alarm (`NpcParty.Pulse`) still ends a held party at its end time. Read Pulse, hook it while held or agree with core.
     After a load past the end with the party held, check the order against the core's End.
   - `Exit()` paths that stay (EA cancels the event, core drops it on the next scan): host deleted or home lot changed
     (`HostedSituation.OnParticipantRemoved`), `Party.CancelAllHouseParties` (Lot.cs:6103, PlumbBob.cs:392, RentScheduler.cs:54).
   - No second party is made while `NpcParty.sNpcParty` is set.
   - Save + load: the hold is runtime only, the save holds EA's own alarms. Order of hold vs EA's first tick unproven.
   - No alarm is nulled or parked by the lane (each deferred alarm is re-armed), so nothing to clean with the switch off.
2. Register the build (`tools/builds.ts`, kind `ts3fixes.far-events-npcparty-1227`, lineage `far-events-npcparty-1227`).
3. Smoke queue (none written): repro = `far-eventcrowd-sv` steps 0-6 and 12-13, then `reflect_call Ts3Fixes.Fixes.FevNpcPartyTest`:
   `start 3`, `away`, `state` (`phase=Held .*errors=0 .*held=[1-9]`); past start `look`, `state` (`brought=[1-9] .*onlot=[1-9]`);
   save + load while held; past end `party=0 .*ended=[1-9]`; unseen arm vs `look` arm. Forbid `HOLD-FAILED` (but a party already
   in the waiting stage now logs it by design). Missing party must FAIL (`mustMatch ^npcparty `). Log the `farevents: order` lines.
   Then `queue.ts --dry-run`, read the text.
4. Registry counters 9503-9510, docs/index.md line, PLAN.md, fix ledger.

## Notes
- After the Hold change a midway view depends on the party still being in DisplayInvitation / PartyStartingSoon when held.
- Stray `C:/ts3wt/f3-build.log`, `f3-edit.py`, `f3-edit2.mjs`.
