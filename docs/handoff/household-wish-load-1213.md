# Household wishes, opportunities and jobs on clouded lots (2026-12-13)

Branch `bugfix/household-wish-load-1213` off `merge/integration-1212e` @7d3a8240c. Switch `householdtargets` (`kHouseholdTargets`, on). Compiled (Steam), one selftest run, NOT RUN in the game, not registered, not gated.

## Findings
- World-file load (new game, first visit): the household is unknown at the mark. Home-capable lots wait for the second mark; no wish exists yet in a new game. A first visit with a carried opportunity was not traced.
- Object wishes: `ActiveNodeBase.NodeSubject` stores only an ObjectGuid (`mObject` looks it up). `ActiveDreamNode.cs:1763` drops the wish when the object is missing, but also when `GameObject.IsObjectValidSubjectForHouseholdDnP` (`GameObject.cs:7837`) is false: only objects on the household's home or in its inventories or hands are valid. The home is never clouded, so these are protected [verified]. Sim wishes hold a SimDescription id, not a lot.
- Save load (real gap): `CslStage` (CloudedSaveLoad.cs) listed lots for the next load without asking the household walk, so the lot of an opportunity target could be out at load. `OpportunityManager.cs:3257` removes an opportunity whose target is null after travel [verified in source]; whether another reader does so after a plain save load is not traced.
- Re-cloud (real gap, small): the household walk (`RcReacher`) did not follow `NodeSubject.mObjectId` or `SourceOrTargetInfo.ObjectId`.
- Work push (real): `GwSkip` returned before EA's push while the job was parked, so the stand-in (`RhHhStandIn`: page in, wait, then go) was never reached.

## Built
- `HwIdLot`: ids in household wishes and opportunities add their lot, in all household walks.
- `CslStage`: a lot the household walk reaches is not listed; unknown household or incomplete walk = no new lot listed. The refused mix shows `household target N`.
- `GoToWorkStaleHook`: a parked household job (`RhHhParkedOcc`) is pushed.

## Left
1. Detection line (household wish or opportunity ended because its object or lot is out) and its NEVER_LOG row: NOT built.
2. Lots kept in extra: not counted. Read `household target N` from the first run with a save.
3. A carried lot (`CarryStage`, docs/1001) keeps its row without the new check.
4. Work push: job change, shift change and a load inside the 3 h window were not traced past the stand-in.
5. `node tools/selftest-all.ts --changed`, fix ledger row, build registration, gate.

Pre-mortem: the household walk reaches more lots than expected, so many stay loaded at the next load; a walk past its 60000 node cap lists no new lot.
