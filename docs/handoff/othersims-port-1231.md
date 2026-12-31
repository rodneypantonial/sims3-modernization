# Other-Sims lane port, step one (2026-12-31)

Branch `merge/othersims-port-1231` from `merge/visitor-clear-1231` @ 99874078b8. Source: PR #2307 at 51986c2f63 against its
base, `git diff refs/review/cc1231-rv1231 refs/review/pr2307-rv1231`. Import commit f73b72800b (75 files: mods/ts3fixes/src,
native/ts3native, mods/ts3agent, tools/setup/build-fixes.ts). Not pushed; no game run, gate or selftest-all.

## Conflicts (14 files) and choices
- CloudedOtherSims, ...Core, ...Mover, ...MoverCore, ...Role, ...Service, ...Tied, CloudedScope, CloudedScopeCore: PR
  version whole. Our side had only the older package M/S form (stubs, `OsHold("not built")`).
- CloudedScopeCore.Household: now `code <= kRecord || code > kNoHh` (an unknown code counts as household).
- CloudedBorn.cs: PR side (adds `MuStep()`, not under the other-Sims switch).
- PatchHandlers.cs: union (ours `cloudedvisitorclear`, `cloudedwholecheck`; PR `clouddesimopp`, `cloudedossituations`).
- Instantiator.cs, build-fixes.ts: kept our `kCloudedVisitorClear`, then the PR block.
- played.cpp: union. Askers are Own, Seal, Lost, Bed (ours), Rows (PR); bed lines and "# row" lines both read and written.
- Our other newer fixes (RtCheckWhole, re-cloud keep rules, save guards) sit in hunks that merged 3-way without conflict
  [inferred from the clean merge, not re-read].

## Switches as compiled
- kCloudedOtherSims=false, kCloudedOtherSimsOwnPass=false, kCloudedOsVisitors=false (PR had true), in Instantiator.cs and
  build-fixes.ts.
- clouddesimopp: no tunable and no SwDefault case, so off (`default: return false`) [verified]; no code change.
- Held: kCloudedOtherSimsHold has service.butler and mummy; kCloudedOtherSimsHeldKinds has mummy.
- kCloudedOtherSimsDeath, kCloudedOsSituations, kCloudedGhostReturn: false.

## Compile (EA 1.69, refs game-copy/assemblies-ea169)
ts3fixes rc 0, ts3agent rc 0, ts3native /DTS3A_TABLE rc 0. No source fix needed.
Steam `build.cmd` (extra): compiled, but its selftest run was cut by a 900 s timeout (rc 124) after reaching the P5 checks.

## Switches-off audit (finding 5), done for the listed sites
Gated (41f6755ded): FqOppTie (history fallback, catches), UdTied, OppResume, OppWaits, NPC re-cloud cancel: on only with
kCloudedOtherSims or clouddesimopp (OppFixOn). DirectSave genie: kCloudedOtherSims. Opportunity tag name: clouddesimopp.
Source pins: tools/selftest/othersims-off. Everything below is read only, not tested.
Kept, already inert off: OsPreg*, OsFreeGenie, EaFixes hooks (role "trying to start", opp tag hooks pass through), OsBu and
OsFv hooks (pass through), OsRolePick, ApplyOtherSimsRole, OsRhBeforeSave, OsSitMayGo, the horse lot filter.
Kept on purpose (rows an earlier session wrote must stay readable and give the Sim back): RowsOpened, sRows.Noted, MuDue,
MuStep, mummy create guard, OsBuStep, OsRhStep.
Needs a decision:
- PlayedSeal calls RowsSave on every save; native "rowsave" rewrites the sidecar even with zero rows (simrows.cpp RowSave).
  Skipping needs care: emptied rows must still be written.
- The opportunity changes came with the tie work and only hold or bring back more NPCs; if they are wanted as a fix that
  acts always, drop OppFixOn.

## Step two: left out of this import
- PLAN.md
- docs/04-re-findings.md
- docs/12387-clouded-lot-visitors.md
- docs/12392-clouded-other-sims.md
- docs/51-inference-ledger.md
- docs/data/builds.json
- docs/data/change-ledger/2026-12.jsonl
- docs/data/fix-ledger.jsonl
- docs/data/gameplay-preconditions.csv
- docs/data/results/2026-12-30-queue-othersims-savematrix-rerun2-ea169-1230.ea-laptop.md
- docs/data/results/2026-12-30-queue-othersims-savematrix-rerun4-ea169-1230.ea-laptop.md
- docs/data/results/2026-12-30-save-matrix.md
- docs/data/swap-stack-audit.csv
- docs/handoff/clouded-burglar-1228.md
- docs/handoff/clouded-butler-1228.md
- docs/handoff/clouded-death-1228.md
- docs/handoff/clouded-held-c-1228.md
- docs/handoff/clouded-held-g-1228.md
- docs/handoff/clouded-held-i-1228.md
- docs/handoff/clouded-held-p-1228.md
- docs/handoff/clouded-held-rh-1228.md
- docs/handoff/clouded-homeless-visit-1228.md
- docs/handoff/clouded-lot-visitors-1227.md
- docs/handoff/clouded-mummy-1228.md
- docs/handoff/clouded-other-m-1228.md
- docs/handoff/clouded-other-r-1228.md
- docs/handoff/clouded-other-sims-1228.md
- docs/handoff/clouded-other-v-1228.md
- docs/handoff/clouded-resort-shift-1228.md
- docs/handoff/clouded-role-save-1228.md
- docs/handoff/clouded-sim-rows-1228.md
- docs/handoff/clouded-sims-join-1228.md
- docs/handoff/clouded-sims-join-redchecks-1229.md
- docs/handoff/clouded-situations-1228.md
- docs/handoff/clouded-vehicles-1228.md
- docs/handoff/othersims-matrix-keepline-1230.md
- docs/index.md
- tools/harness/precheck.ts
- tools/harness/queues/archive/README.md
- tools/harness/queues/archive/clouded-lot-visitors-1227.json
- tools/harness/queues/drafts/README.md
- tools/harness/queues/drafts/clouded-other-r-1228.json.draft
- tools/harness/queues/drafts/othersims-death-1228.json.draft
- tools/harness/queues/itemid-saveload-1228-ea169.json
- tools/harness/queues/othersims-kinds-ea169-1228.json
- tools/harness/queues/othersims-kinds2-ea169-1228.json
- tools/harness/queues/othersims-savematrix-ea169-1229.json
- tools/harness/queues/othersims-savematrix-rerun1-ea169-1230.json
- tools/harness/queues/othersims-savematrix-rerun2-ea169-1230.json
- tools/harness/queues/othersims-savematrix-rerun3-ea169-1230.json
- tools/harness/queues/othersims-savematrix-rerun4-ea169-1230.json
- tools/harness/queues/othersims-savematrix-rerun5-ea169-1230.json
- tools/harness/repro-loop.ts
- tools/harness/repro.ts
- tools/harness/repros.json
- tools/harness/save-matrix.ts
- tools/harness/sets/proven-fixes.txt
- tools/harness/verdict.ts
- tools/selftest-all.ts
- tools/selftest-lock.ts
- tools/selftest-pure.txt
- tools/selftest/cloudedheldkinds/HeldKindsTest.cs
- tools/selftest/cloudedheldkinds/run.ts
- tools/selftest/cloudscope/ScopeTest.cs
- tools/selftest/cloudscope/run.ts
- tools/selftest/ghostreturn/GhostReturnTest.cs
- tools/selftest/ghostreturn/run.ts
- tools/selftest/householdexempt/sites.json
- tools/selftest/itemid/ItemIdTest.cs
- tools/selftest/itemid/run.ts
- tools/selftest/othersims-butler/ButlerTest.cs
- tools/selftest/othersims-butler/RowStub.cs
- tools/selftest/othersims-butler/run.ts
- tools/selftest/othersims-genie/GenieTest.cs
- tools/selftest/othersims-genie/run.ts
- tools/selftest/othersims-mover/MoverTest.cs
- tools/selftest/othersims-mover/run.ts
- tools/selftest/othersims-mummy/MummyTest.cs
- tools/selftest/othersims-mummy/run.ts
- tools/selftest/othersims-opportunity/OppTest.cs
- tools/selftest/othersims-opportunity/run.ts
- tools/selftest/othersims-pairs/PairsTest.cs
- tools/selftest/othersims-pairs/run.ts
- tools/selftest/othersims-pregnant/run.ts
- tools/selftest/othersims-review/run.ts
- tools/selftest/othersims-role/RoleTest.cs
- tools/selftest/othersims-role/run.ts
- tools/selftest/othersims-rolehours/RoleHoursTest.cs
- tools/selftest/othersims-rolehours/run.ts
- tools/selftest/othersims-service/ServiceTest.cs
- tools/selftest/othersims-service/run.ts
- tools/selftest/othersims-vehicle/VehicleTest.cs
- tools/selftest/othersims-vehicle/run.ts
- tools/selftest/othersims-visitor/VisitorTest.cs
- tools/selftest/othersims-visitor/run.ts
- tools/selftest/othersims/OsVisitTest.cs
- tools/selftest/othersims/OtherTest.cs
- tools/selftest/othersims/SituationGroupTest.cs
- tools/selftest/othersims/run.ts
- tools/selftest/othersimsdeath/DeathTest.cs
- tools/selftest/othersimsdeath/run.ts
- tools/selftest/recloud/RecloudTest.cs
- tools/selftest/recloudtrigger/run.ts
- tools/selftest/reprostep/run.ts
- tools/selftest/savebarrier/SaveOverlapTest.cs
- tools/selftest/savekept/SaveKeptTest.cs
- tools/selftest/simrows/SimRowsTest.cs
- tools/selftest/simrows/run.ts
- tools/selftest/unloaddesim/run.ts
- tools/selftest/waitinglocals/run.ts
- tools/selftest/waitinglocals/waiting-hooks.txt
- tools/swap-stack-audit.ts

builds.json: drop rows not built from our tree (finding 7).

## Native selftest, 2026-12-31
Ran to the end once with rc 1 at played-test.h:363; fixed by 89c300dfb1, green since.
Compiles (EA 1.69) and TS selftests were run at 41f6755ded, before the later commits on this branch.

## Review fixes A to I, 2026-12-31
Done: A (household queues read in OsTiedAsk, before the ride answers; it also feeds the visitor clear's tie test, so that holds more with the lane off), B (kCloudedOtherSimsDeathTest, off), C, D, E (comment reworded; EA's source not opened), F, G, H.

I not done (read only): OsSitNpcParty / OsSitGoHere run inside DhKeeps -> OsSitMayGo, and DhKeeps serves both asks (OsInSituation, visitor clear, identity and urn checks) and acting paths (FarTake, FarSimT4, frozen page-out, re-cloud), with a memo. Splitting needs an "acting" argument through those callers: NpcParty would remove the guest and GoHere would write mFailureHandledSims only when it is set, while asks still answer "may go" (or hold) without writing. Only reached with kCloudedOsSituations on (off).

Checks after the fixes (EA 1.69): ts3fixes and ts3agent build; othersims, othersims-mover, othersims-off, visitorclear, visitorcount pass; householdexempt fails, see below.
- householdexempt: 88 FAIL "unlisted or changed scope site" (sites.json was not updated by the port). New lines from these fixes among them: CloudedOtherSimsTied.cs (2), CloudedOtherSimsDeath.cs OsUrnOrphan home test (1). Base count not measured. To do: review the sites and list them.
- No mutant lines added for the new code; run-mutants and selftest-all not run.

## Release merged into the lane (2026-12-31)

Merged `a263245b75` (merge/clouding-final-1231). Conflicts: PatchHandlers.cs name list (release list plus `clouddesimopp`,
`cloudedossituations`); CloudedRecloud.cs walk (release `Over`/`WishWalkDrop` plus our `OppWalkDrop`). One test stub
added: `OsRhBeforeSave` in SaveOverlapTest.cs. played.cpp and simrows.cpp did not change.
- New release callers: the trigger's ring-gated `VcClearNow` pre-check; it removes through the visitor clear, which already
  asks `OsAsk` (CloudedVisitorClear.cs:521). `recloud-rheject` (harness op, test saves only) cancels a kept NPC's queue
  without it. [read from the diff by keyword, not every line]
- Every tunable present in a263245b75 keeps its value, except kCloudedOtherSimsHold (ours adds entries). The rest of the
  difference is the lane's own tunables, switches false.
- Checks: ts3fixes and ts3agent (EA 1.69) and native build with selftest ok; selftests othersims, othersims-mover,
  othersims-off, visitorclear, visitorcount, recloudtrigger, recloud, savebarrier exit 0.
- householdexempt FAILS: 87 unlisted sites (88 before) and 1 pinned site, FarSimSearch.cs
  `Household act = Household.ActiveHousehold;` (the release does not touch that file). sites.json not bulk-edited.

## Unlisted scope sites of householdexempt (sorted, not edited)

List: `node tools/selftest/householdexempt/run.ts --list`, UNLISTED lines. 86 sites: safe: guard present 51, safe: read only 24, safe: applies to all 5, safe: test harness 5, closer look 1, needs an exemption 0.
A "*" in "read" means the surrounding code was read [verified]; the others are judged from the line itself [inferred]. The selftest stays red until these are listed in sites.json with a covering test.

| Site | Group | Read | Reason |
|---|---|---|---|
| CloudedGhostReturn.cs:55 | safe: guard present | * | ghost's grave ownership goes into the scope record that the return decision tests |
| CloudedOppTarget.cs:33 | safe: guard present | * | OppAway answers null for a player-scope target |
| CloudedOppTarget.cs:71 | safe: read only | * | player's own panel click, active Sim's opportunities |
| CloudedOtherSims.cs:271 | safe: guard present |  | household on the lot: pushes dropped, lot stays |
| CloudedOtherSimsButler.cs:84 | safe: read only | * | reads the three households for the butler test |
| CloudedOtherSimsButler.cs:85 | safe: guard present | * | unknown or active family counts as household: butler held |
| CloudedOtherSimsButler.cs:159 | safe: read only | * | compares the butler row's household id |
| CloudedOtherSimsDeath.cs:37 | safe: read only |  | reflection signature lookup of EA's method |
| CloudedOtherSimsDeath.cs:60 | safe: guard present |  | household Sim keeps the lot |
| CloudedOtherSimsDeath.cs:106 | safe: read only | * | fact: is this the played home lot |
| CloudedOtherSimsDeath.cs:125 | safe: guard present |  | household asked again before the first death step |
| CloudedOtherSimsDeath.cs:230 | safe: read only | * | home lot test: the grave stays there |
| CloudedOtherSimsDeath.cs:245 | safe: read only | * | horse test, lot holds |
| CloudedOtherSimsDeath.cs:253 | safe: guard present | * | no grave watch on the played home lot |
| CloudedOtherSimsDeath.cs:271 | safe: guard present | * | fade path re-asks household before the urn rule |
| CloudedOtherSimsDeath.cs:279 | closer look | * | OsGraveRule can destroy an urn; the fade path re-asks CqHouseholdDesc, the orphan path (UrnOrphan, line 233) does not, it relies on the test before the first step |
| CloudedOtherSimsDeathTest.cs:62 | safe: test harness |  | death test report |
| CloudedOtherSimsDeathTest.cs:86 | safe: test harness |  | death test picks a lot without a clouded or seen state |
| CloudedOtherSimsDeathTest.cs:95 | safe: test harness |  | death test skips household parents |
| CloudedOtherSimsDeathTest.cs:117 | safe: test harness | * | death test refusal |
| CloudedOtherSimsDeathTest.cs:121 | safe: test harness | * | death test memo, in memory only |
| CloudedOtherSimsGenie.cs:22 | safe: read only | * | passes IsPlayerDesc into the genie decision |
| CloudedOtherSimsHeld.cs:59 | safe: read only | * | read for the held-Sim kinds |
| CloudedOtherSimsHeld.cs:68 | safe: guard present | * | active or unknown household owns the resort: held |
| CloudedOtherSimsHeld.cs:77 | safe: guard present | * | active or unknown lot owner: social worker held |
| CloudedOtherSimsHeld.cs:87 | safe: guard present | * | police call: requesting Sim tested |
| CloudedOtherSimsHeld.cs:91 | safe: guard present | * | any household teen holds the call |
| CloudedOtherSimsHeld.cs:96 | safe: guard present | * | household or seen: timer reset |
| CloudedOtherSimsHeld.cs:102 | safe: guard present | * | household passed to the plan |
| CloudedOtherSimsHeld.cs:174 | safe: guard present |  | household Sim: no |
| CloudedOtherSimsMummy.cs:140 | safe: guard present | * | household Sim: mummy kept |
| CloudedOtherSimsMummy.cs:173 | safe: applies to all | * | waits for the guard and the NPC household |
| CloudedOtherSimsMummy.cs:180 | safe: guard present | * | Sim outside the NPC household is never made or ended |
| CloudedOtherSimsMummy.cs:238 | safe: applies to all | * | removes only the description from the NPC household |
| CloudedOtherSimsPairs.cs:50 | safe: guard present |  | either side of the pair in the household: hold |
| CloudedOtherSimsPregnant.cs:45 | safe: guard present | * | player-scope pregnancy left to EA |
| CloudedOtherSimsPregnant.cs:50 | safe: guard present | * | player flag passed to Keeps |
| CloudedOtherSimsPregnant.cs:71 | safe: guard present | * | player flag passed to Count |
| CloudedOtherSimsPregnant.cs:88 | safe: guard present | * | player-scope is never late |
| CloudedOtherSimsPregnant.cs:94 | safe: guard present | * | player-scope tries unchanged |
| CloudedOtherSimsRole.cs:59 | safe: read only |  | role kind filter |
| CloudedOtherSimsRole.cs:71 | safe: guard present | * | leave answer; OsAsk tests household before the role question |
| CloudedOtherSimsRole.cs:95 | safe: read only |  | staff start facts for the core |
| CloudedOtherSimsRole.cs:96 | safe: read only |  | staff start facts for the core |
| CloudedOtherSimsRole.cs:216 | safe: applies to all |  | counts an inactive NPC animal role back |
| CloudedOtherSimsRole.cs:225 | safe: guard present | * | restores a staff Sim the mod took out, not one of the played household |
| CloudedOtherSimsRoleHours.cs:54 | safe: guard present | * | no household or active household counts as household |
| CloudedOtherSimsRoleHours.cs:55 | safe: guard present | * | household body test |
| CloudedOtherSimsRoleHours.cs:85 | safe: read only | * | tourist leave facts, asked after OsAsk's household test |
| CloudedOtherSimsRoleHours.cs:89 | safe: read only |  | role facts for the core |
| CloudedOtherSimsRoleHours.cs:90 | safe: read only |  | role facts for the core |
| CloudedOtherSimsRoleHours.cs:154 | safe: guard present | * | household passed to AfterEnd |
| CloudedOtherSimsRoleHours.cs:188 | safe: applies to all | * | post restart, gives a role its Sim back |
| CloudedOtherSimsRoleHours.cs:219 | safe: applies to all |  | keep test of the role switch |
| CloudedOtherSimsService.cs:65 | safe: read only |  | NPC household fact |
| CloudedOtherSimsService.cs:72 | safe: read only | * | player lot fact for the service decision |
| CloudedOtherSimsSituationScope.cs:32 | safe: guard present | * | OsSitHousehold holds household events |
| CloudedOtherSimsSituationScope.cs:56 | safe: read only |  | object kinds that the scan passes over |
| CloudedOtherSimsSituationScope.cs:98 | safe: guard present |  | household Sim not removed from the party |
| CloudedOtherSimsSituationScope.cs:147 | safe: guard present |  | household description holds |
| CloudedOtherSimsSituationScope.cs:204 | safe: guard present |  | household Sim on the list holds |
| CloudedOtherSimsSituationScope.cs:217 | safe: guard present |  | household Sim holds |
| CloudedOtherSimsSituationScope.cs:219 | safe: guard present |  | household description holds |
| CloudedOtherSimsSituationScope.cs:223 | safe: guard present |  | unfound or household description holds |
| CloudedOtherSimsSituationScope.cs:227 | safe: guard present |  | unfound or household Sim holds |
| CloudedOtherSimsSituationScope.cs:231 | safe: guard present | * | unknown, active or travelling household holds |
| CloudedOtherSimsSituationScope.cs:238 | safe: guard present |  | selected object in the household holds |
| CloudedOtherSimsSituations.cs:194 | safe: read only |  | pure core predicate |
| CloudedOtherSimsTied.cs:25 | safe: guard present | * | Sim queued by the household is tied |
| CloudedOtherSimsTied.cs:72 | safe: guard present | * | only a household Sim's queue ties |
| CloudedOtherSimsVehicle.cs:41 | safe: guard present | * | household or selected Sim is ours |
| CloudedOtherSimsVehicle.cs:60 | safe: read only |  | scope fact for the vehicle core |
| CloudedOtherSimsVehicle.cs:97 | safe: read only |  | vehicle owner read |
| CloudedOtherSimsVehicle.cs:98 | safe: guard present | * | unknown or active owner: not in car, kept |
| CloudedOtherSimsVisitor.cs:49 | safe: read only | * | lot allowed test, far and unseen |
| CloudedOtherSimsVisitor.cs:91 | safe: guard present | * | player home and neighbour lots left out |
| CloudedOtherSimsVisitor.cs:119 | safe: guard present | * | household Sim never a visitor to send off |
| CloudedOtherSimsVisitor.cs:124 | safe: read only | * | EA removes only NPC household Sims |
| CloudedOtherSimsVisitors.cs:80 | safe: read only | * | lot scope read |
| CloudedOtherSimsVisitors.cs:83 | safe: guard present | * | any household Sim on the lot marks it |
| CloudedOtherSimsVisitors.cs:138 | safe: guard present |  | household or changed scope: stop |
| CloudedOtherSimsVisitors.cs:234 | safe: guard present |  | household or other scope: stop |
| CloudedOtherSimsVisitors.cs:267 | safe: guard present |  | household: reason set |
| FarSimRebuild.cs:145 | safe: guard present | * | opportunity tie, unknown scope or a throw holds |
| FarSimSearch.cs:403 | safe: guard present | * | player-scope target may not leave |
| FarSimSearch.cs:468 | safe: guard present | * | player-scope target never waits early |

## Household safety follow-up (2026-12-31)
- Urn: `OsGraveRule` asks `CqHouseholdDesc` (and `IsValidDescription`) at the destroy; a kept, unplaced urn is placed. a10313dc75.
- Fix I: `OsSitOn()` gates `OsSitMayGo` (both acts) and the deferred `RemoveGuest`. 3afe896ed4. Not done: with the switch on,
  ask-only paths through `DhKeeps` still run the acts (the ask/act split above).
- householdexempt: all sites listed, none left (87 entries), green with 135/135 mutants. 829234a32e. Entries without a
  covering case say so in `test`.
- Seen, not changed: the burglar/repoman/police and party sites exempt the household from more than teleports, fakes and
  save changes may require (docs/1024); not audited against that rule.
- ts3fixes built for EA 1.69 (absolute `TS3_BUILD_DIR`; a relative one failed with CS0006). Native selftest: see the green entry below
  (played-test.h:363). ts3agent and ts3native not rebuilt (no change there).

## Two open points closed, 2026-12-31
- Native selftest: green, run to the end. The red at played-test.h:363 was a port error (the merged "open unsaved" line
  dropped the bed reset), fixed by 89c300dfb1; the later "still red" lines above were stale. The release head c82f279ec4 has
  the reset (played.cpp:602), so it is not red there [source compare, not run]. One first run stopped at selftest.cpp:2449
  (SvCrashSave); the rerun passed.
- Fix I ask/act split done: DhKeeps only asks, `OsSitActHolds` runs the acts at the commit points. Source pin plus mutant in
  othersims; no behaviour case (the walk needs the game). Not run in game.
- Inferred / left: the commit is per body, so a lot can still be refused later for another Sim after a guest was removed.
  With two events on one Sim, the go-here mark can be written in the pass where a party removal starts. The WooHoo wait
  clock and the hold log line still start on a question (our own memory only).

## Holds fixes, 2026-12-31 (memory lanes/othersims-holds-1231.md)

Done (5738d3f70e and the handoff commit): review points 1-3. Caller held before HeldSimsCore.Police, no caller is not
household in OsPtWhy, OsTravel helper (travel household only when not null) in scope, repo settle, resort and social
tests. Source pins with mutants only, no behaviour test.

Not done, in order:
2. Police with a burglar. Held.cs OsHeldWhy: use only OsBurglarOn(lot). HeldSimsCore.Police: teen plan before burglar;
   Leave releases after the 120 sim-minute limit (first ask noted in sOsPtSince) and only with nobody in a car.
   OsVisitorAsk: false when mBurglar is null, destroyed or not in a BurglarSituation, and for calls with teens or curfew.
3. Teens in the car. Verified in IL, EA 1.69 and 1.67 alike (183 bytes, same code):
   PoliceSituation/BringTeensHome::OnRouted(Sim, float32), with mNeedToTeleport false, calls
   AddExitReason((ExitReason)64 = Finished) on each teen. It is the success and failure callback of the drive.
   Plan: at the limit PtPlan returns a "tell" result; answer it as OtherSimsCore.kPush (lot stays held, skips the slot
   refusal at OsAskBody line 86, which would turn a kLeave answer for anyone in a car into "slot"). Tell once per teen.
   OPEN: kPush answers are carried out only by OsPass (OsPairPush/OsVhPush loop), which is the test driver
   (kCloudedOtherSimsOwnPass off). CloudedVisitorClear acts on kLeave only, so it needs its own commit point.
4. Burglar gaps (OsVisitCore.Plan theft/fight stuck: cancel once, settle at a later ask; lot without a household).

Checks after step 1: othersims --mutate ok (25 tried), othersims-off, belongings, unloaddesim, householdexempt rc 0.
ts3fixes EA 1.69 rc 0 with absolute TS3_BUILD_DIR=<wt>/build/ea169 and TS3_REF_DIR=<main>/game-copy/assemblies-ea169.

## Ask/act split of the visitor watch, and teens in the car: design only, 2026-12-31

NOTHING BUILT in this round (reading used up the context). No code or test changed after 5f1580bf2d; line numbers are that commit's.

### Item 1: the split
Callers of `OsAsk` [verified by grep]; today every one of them acts. All six should be questions:
CloudedVisitorClear.cs:71 `VcOtherType.May`, :74 `VcOtherType.Remove` (`OsLeave` does the exit), :521 `VcAsk`;
CloudedOtherSims.cs:264 `OsMayClear` (OsPass, test driver), :321 `OtherSimsCheck` (says "read-only");
CloudedOtherSimsPairs.cs:64 `OsPairPush` (the push itself is the act).
`VcAsk` is called at CloudedRecloudTrigger.cs:591 and CloudedVisitorClear.cs:572 and 595: all questions.

TRAP [verified in code]: a commit point in `VcClearNow` never runs for these Sims. `OsVisitorAsk` always holds, so `VcOnlyLeavers` is
false, CloudedRecloudTrigger.cs:353 sets kWait and `VcClearNow` is not called for the lot. Today the watch acts only because the scan's
question acts. Putting the act in `VcClearNow` alone would switch the burglar settle off without any red test.

Plan:
- `OsAskBody(s, lot, carriers, bool act)`, passed on to `OsServiceAsk`, `OsVisitorAsk`, `OsHeldAsk`. `OsAsk` = false, new `OsAct` = true,
  so every gate (household, switch, leaving, tied, held back, seen) stays in front of the act. `OsServiceLeave` asks with false.
- `OsVisitWatch`: a question computes the plan, but does not write `sOsVisitSeen`, `Nudged` or `Verdict` and starts no plan branch; the
  answer stays kHold. `OsPtWhy` and `OsPtLeaving`: a question reads the clock, only the act starts or clears it.
- Commit point: at CloudedRecloudTrigger.cs:353, when the lot is kReady and occupied and `VcOnlyLeavers` said no, call one
  `OsActOn(lot)`: any household Sim on the lot = nobody is touched, else `OsAct` for each Sim on it (`VcOnlyLeavers` stops at the
  first one that holds, so it cannot be reused for this). The same in OsPass.
- Tests: core case "a question leaves theft, officer and Sim untouched" (red without the flag); pin the caller list above by file and
  count, so a new caller fails until it is listed as question or act; pin the commit point at the trigger line. Mutants for each.
- Not checked: whether the other `Os*Ask` functions (mover, ghost, mummy, butler, OsFv, staff) write anything.

### Item 2: teens in the car
PoliceSituation/BringTeensHome in IL, EA 1.69 [verified; 1.67 was compared only for OnRouted, in the earlier round]:
- `Init` forces `GetInCarPassenger` on each teen. `OnTeenInCar` (success and failure) forces `Wait` on the teen and counts mTeensInCar;
  only when the count equals Teens.Count does the officer get `DriveToLotInServiceCar`, with `OnRouted` as success and failure callback.
- `OnRouted` with mNeedToTeleport false frees the parking spot, then adds exit reason 64 to each teen. `Wait` has `OnTeenOutOfCar` as
  callback: it lowers the count and at 0 or less ends the state (MakeSimGoHome for each teen and `Leave`, or a lecture).
- `Leave.OnRoute` ends in Exit(): EA ends the call itself after that.
Two stuck cases follow, and they need different acts [inferred]:
  a. The officer is driving and never arrives. Telling the teens directly would end the state while his drive still runs, which EA does
     not do. Better: end HIS drive, so EA's failure callback `OnRouted` frees the parking spot and tells the teens.
  b. Not all teens got in, so no drive was started: exit reason 64 once for each teen in the car.
OPEN, read first: does `DriveToLotInServiceCar` stop on an exit reason and still call the failure callback; does the end of `Wait` take
the teen out of the seat, or the next interaction. If either is no, the act can leave a Sim in the slot.
Plan: `PtPlan` gets a separate "tell" result (state BringTeensHome only, in the car, minutes >= limit). A question reports it as a hold;
only `OsAct` carries it out, noted per call before it starts. Household and seen stay first in PtPlan, so a household or selected teen is
waited for. Never Exit() with somebody in the car. The lot stays held until EA's Leave or `OsPoliceEnd` ends the call.
IL: `game-copy/othersims-port-1231-scratch/pSystems.il` in the main checkout (git-ignored), ildasm beside it.

### Not started: tests for the three household sites of the last round.

### What can still hold a lot
Teens or officer in the police car (no limit); a household teen or caller (on purpose); a burglar or repo man until the scan settles him;
a seen Sim; an exit that timed out (`sOsFailed`).

### A game run must show
- Last round (5a079ded06 to 5f1580bf2d): a stuck burglar on a lot without a household leaves; an officer whose burglar is gone leaves; a
  curfew call beside a burglar ends; an officer in `Leave` past 120 sim-minutes no longer holds. Each: the lot goes out, no script error,
  no Sim lost.
- Item 1 once built: `OtherSimsCheck "lot <hex>"` repeated on a burglar lot changes nothing, and the scan still settles the burglar.
- Item 2 once built: cases a and b each end with every teen at home or on the way, officer and car gone by EA's own Leave; a call with a
  household teen is untouched past the limit.

## Ask/act split: built, behaviour tests open, 2026-12-31 (second round)

Built (replaces "Item 1" of the design above; "NOTHING BUILT" there is about the round before):
- `OsAsk` is a question for all six callers. `OsAct` is the same body with act = true and has one caller, `OsActOn(lot)`, both in
  CloudedOtherSims.cs. The flag goes through `OsServiceAsk`, `OsVisitorAsk`, `OsVisitWatch`, `OsHeldAsk`, `OsHeldWhy`, `OsPtWhy`, `OsPtLeaving`.
  A question reads the visit and police clocks and never starts or clears them. `OsServiceLeave` and `OsHeldLeave` ask with false.
- `OsActOn` runs from `RtScanSlice` (CloudedRecloudTrigger.cs, the line where `VcOnlyLeavers` says no; only with `VcOn()`) and from
  `OsPass` (test driver). The trap was read again in code and is right: `VcOnlyLeavers` false gives kWait, `VcClearNow` never comes.
- `OsActOn` does nothing with the switch off, in a save, pause, trip or non-live state (`DrHeld`), while a page job runs (`RtGate`),
  while a Sim is leaving the lot, on a festival refusal, or with one household, selected or unknown-scope Sim on the lot (`VcPlayer`).
  A Sim in sight is stopped by "seen" in `OsAskBody`, before the watch.
- For the teens job: carry out the "tell" result only where `act` is true in `OsPtWhy` / `OsHeldWhy`.

Tests: only TEXT PINS were added to tools/selftest/othersims (caller list by file, nine pins on the split; their mutants only prove
that the pin text is matched). They do not run the code.

NOT DONE, next in order:
1. Behaviour test: compile the real method text of OsAsk/OsAct/OsActOn/OsAskBody/OsServiceAsk/OsVisitorAsk/OsVisitWatch against stub Sims and
   situations. Cases: questions repeated change nothing; the scan settles the burglar once and `VcOnlyLeavers` then says yes; a household,
   selected or unknown-scope Sim on the lot, a seen burglar, a save, trip or page job: untouched. A mutant for each.
2. The three household sites without a covering case (CloudedOtherSimsVisitors.cs in householdexempt/sites.json, "no covering case"): the
   active/travel read and the return in `OsHomeless`, and the scope recheck in `OsVisitExitEmpty`. The same stub harness can cover them.
3. After the change: othersims --mutate, othersims-off, othersims-mover, recloudtrigger, visitorclear, rhcloud rc 0; ts3fixes EA 1.69 rc 0.
   rhcloud's pin and three householdexempt entries were updated for the new lines. householdexempt takes over 3 minutes: read its rc
   (build/othersims-port-1231-hx.log) before relying on it.
4. Seen, not changed: the settle also ends the officer's situation without asking whether the OFFICER is in sight or household.
5. Other questions still keep memory-only clocks and records (pairs, vehicles, role hours, woohoo): no Sim is changed, not split.

## Officer checks, and the verdict on the other clocks, 2026-12-31 (third round)

Built: `OsOfficerStays(cop)` in CloudedOtherSimsVisitors.cs. It is asked before both settles (`OsVisitExitEmpty`, `OsVisitSettle`) and
before the cancel of a stuck fight or theft. A household, selected or unknown-scope officer (`CqHousehold`), or one `TownieUnseen` does
not clear: nothing is done and EA's course goes on for officer AND burglar; the next scan asks again. It asks what the burglar is asked,
so an officer who sits in the car counts as seen. This closes point 4 of the list above. The tests for it are TEXT PINS only.

NOT DONE: the whole of points 1 and 2 above (behaviour tests with stubs, the three household sites). No harness was started.
The othersims selftest has NO game stubs: it compiles only the pure cores. The harness has to be written from nothing.
Real methods to compile: OsAsk, OsAct, OsActOn, OsAskOr, OsAskBody (CloudedOtherSims.cs), OsServiceAsk, all of CloudedOtherSimsVisitors.cs,
OsVisitCore.cs, OtherSimsCore, VcAsk and VcOnlyLeavers. Stub: CqHousehold, TownieUnseen, DrHeld, RtGate, OsTiedAsk, OsHeldAsk.

Clocks written by a question, read in code:
- Pairs (`OsPairOf`): harmless. The clock only turns hold into push. Only `OsPairPush` acts on a push, called by `OsPass` (own pass, off),
  and the visitor clear takes only kLeave. `OsPollPairs` drops the record when the two part.
- Vehicles (`OsVhRecord`): harmless for the same reason. The records are cleared only by `OsReset`; they are small.
- WooHoo (`OsSitWooHoo`): leave it in the question. The act (`OsSitActHolds`) comes only after the question says "may go", so a clock
  started only by the act would never start and the lot would hold for good. The record belongs to one situation object
  [inferred: EA makes a new one for each WooHoo].
- Role hours (`OsRhMinutesHere`): FIXED. cc7f98f62c dropped the record of a Sim off the lot. That also dropped, on every step, the
  record of a Sim that holds the lot without standing on it, so its "role transit" wait never ended and the lot stayed loaded.
  bugfix/othersims-dropleft-1231: `DropLeft` keeps the record while the Sim is on the lot or `OsHolds` (the test `OsMayClear` asks
  by) says it holds it.
  Cost bound (review fix, 2026-12-31): the on-lot test is exact, every sim step. Off the lot only that Sim is scanned: at once when
  first seen off, then every 2 s real time (`kOsRhScanUs`), at most 2 scans a step (`kOsRhScans`), longest overdue first; between
  scans the last answer stands. Worst case a step: 2 one-Sim scans, each at most one route walk (about 1 ms or more for a
  5000-node route [inferred]), plus one cheap read per record. A Sim that stopped holding is dropped within 2 s plus
  ceil(R/2) sim steps (R = records off the lot, at most `kCqMemoMax`); a Sim first seen off the lot within ceil(R/2) steps. One
  that stops holding and is back on the lot inside that window keeps its clock. The scan uses `RtMoversOf` and its own sample
  cache, so the trigger's samples and cost lines are not touched. A read that throws drops that record only.
  A scan of one is its own grouping: a lone passenger reads "no-driver" and holds, a lone driver misses its riders.
  Cases: othersimsbehave group 6. Unproven: no game run, step cost not measured.
  Review fix (2026-12-31): one record per Sim and lot (`OtherSimsRoleHoursCore.Key`), so a Sim on one lot and queued on another
  keeps both clocks. Group 6 mutants 20/20, othersims mutations 50 all killed, ts3fixes Steam 1.67 compile ok.
  Known limit: a driver that holds only through its riders loses its record (the scan of one misses them).

## Takeover from the Lenovo, 2026-12-31: role-hour clock, waitinglocals, teens question

- cc7f98f62c role hours: the clock goes on the first sim step that finds the Sim off the lot, and on switch off. Cases in
  HeldTest.cs ("left and back" is red without the removal). The off-lot holder it left held for good: see "Role hours" above.
- 7be44d3d61 waitinglocals: two causes, OneShotFunction (now OneShotFunctionTask) and the OsFvFindHook locals (walk moved to
  OsFvFind). A save while EndRole or Exit is pending or sleeping now drops the rest of it; the next scan asks again [inferred].
- Teens in the police car: NOT BUILT, stopped at the open question of "Item 2" above. Does DriveToLotInServiceCar stop on an exit
  reason and still call its failure callback (OnRouted), and does the end of Wait take the teen out of the seat? If either is no,
  the act can leave a Sim in the car slot. The IL named there (game-copy/othersims-port-1231-scratch/pSystems.il) is not on this
  machine; disassemble Sims3GameplaySystems.dll to answer. The "tell" result is carried out only where `act` is true.
- EA 1.69 compile: not possible on this machine, no game-copy/assemblies-ea169 and no EA install registered (Steam only).
- Checked on 7be44d3d61: ts3fixes Steam 1.67 compile, othersims --mutate, othersims-off, othersims-mover, visitorclear, recloudtrigger, rhcloud, householdexempt, waitinglocals all rc 0 (68 no-sleep proofs not re-verified in waitinglocals: callgraph index or assemblies absent). No gate, no selftest-all, no game run.

## Teens in the police car: the two open questions answered, 2026-12-31

Source: Steam 1.67 `Sims3GameplaySystems.dll`, IL and decompiled code, no game run. [V] = read in the code (offset where taken),
[I] = inferred. EA 1.69 was not read for this section.

**1. Does the drive stop on an exit reason, and is `OnRouted` still called? Yes, but not for every reason, and it ends as a success.**
- Only the officer (the driver) counts. `VehicleScriptAdaptor.OnAboutToStartFollowingRoute` narrows the reasons to 0x209B30 (IL_0012,
  IL_001e) [V]: HigherPriorityNext, UserCanceled, PriorityOverride, CanceledByScript, CancelledByPosture, InterruptionRequested,
  BuffFailureState, SynchronizationFailed. **Finished (64) does not stop a drive that is under way.** Use CanceledByScript (0x200).
- Exit reason: the route ends as cancelled, `CarNpcManager.DriveFromPointToMatrixWithinTime` gets false, moves the car to the parking
  spot itself (IL_0067) and returns true (IL_0075) [V]. `DriveToLotInServiceCar.Run` then returns true, so `OnRouted` comes through
  the completion callback. EA passes the same method for both callbacks.
- Route plan failure or route failure: the same teleport, the same success [V].
- Too slow: EA has its own limit, an alarm after the drive time (30 sim minutes here, IL_003b) that teleports the car and ends the
  route as a success [V]. So case a is mostly the officer's walk to the car, which has no limit; an exit reason ends that walk too. The
  result of `RouteToAndGetIn` (IL_0160) is ignored and `InitCarForLotRoute` puts him in the driver seat [V].
- No parking spot: Run returns false, `OnRouted` as failure callback. No car path at all: he walks to the front door; `OnRouted`
  comes after that walk, as success or failure [V].
- Officer reset: `InteractionQueue.OnReset` stops each interaction (IL_0097) and `CleanupInteraction` calls the failure callback
  (IL_006e) [V]. An exception leaves Run without a callback; the callback then depends on the reset that follows [I].
- Car destroyed during the drive: the alarm finds no car and does nothing [V]. Whether the officer wakes was not traced: OPEN.
- Exception to all of this: with SuspensionRequested (0x80000) set, `InteractionQueue.RemoveInteraction` skips the cleanup (IL_008e),
  so there is no callback [V]. Never use that reason.

**2. Does the teen leave the seat when `Wait` ends? Yes.**
- Normal end or exit reason: `PoliceSituation.Wait.Run` itself calls `Vehicle.GetOut` on the teen after the loop, when his posture is
  `SittingInVehicle` (IL_0012, IL_002a, IL_0046) [V]. This is before `OnTeenOutOfCar`, which runs when the interaction leaves the queue.
- `Car.GetOut` detaches him, looks for a good spot beside the car, places him there, takes him off the passenger list and pops the
  posture (IL_0058, IL_00ff, IL_0129, IL_0131) [V]. The slot is free after the detach, because EA looks for a free slot by its content.
- Reset: `SittingInVehicle.OnReset` calls `GetOut` (IL_003e) and then resets him once more (IL_005b) [V]. The callback comes first and
  the seat second, within the same reset.
- `Wait` removed from the queue before it ran: its own `GetOut` does not run. The next interaction that needs him standing takes him
  out through `Vehicle.GetOutOfVehicle`, the standing transition of the posture [V].
- **If nobody takes him out:** he stays attached to the slot and moves with the car. `PoliceSituation.CleanUp` destroys the car
  (IL_0044), and `GameObject.Destroy` destroys every object in its containment slots (IL_0089, IL_00a8, IL_00b7); no police car class
  overrides that [V]. The passenger seats are such slots [I]. So a teen left in the seat would be **destroyed with the car**, not
  only stuck. "Never Exit() with somebody in the car" is a hard rule.

**3. What EA does, and the cleanup we need.** EA relies on the `GetOut` inside `Wait`; `BringTeensHome` and `CleanUp` have no second check
before the car is destroyed [V]. No extra cleanup is needed on the normal way out. If one is ever needed, it is `Vehicle.GetOut(teen)` on
the car he sits in.

**Changes to the design of Item 2**
- Case a: give the officer CanceledByScript, only while `DriveToLotInServiceCar` is his running interaction. Reasons are cleared just before
  an interaction runs, so one given earlier is lost [V]. Do not call `OnRouted` ourselves and do not touch the teens.
- Case b as designed is **not safe**. `OnTeenInCar` also counts a teen whose walk failed, so the drive is missing only while some teen's
  `GetInCarPassenger` has not ended [V]. Ending the `Wait` of the teens in the car brings the count to 0 and starts `Leave`; the late teen
  can then still get in, get a new `Wait` that nobody ends, and be in the seat when the car is destroyed [I]. Instead give CanceledByScript
  to the **late** teen while `GetInCarPassenger` runs (his get-in route accepts it, mask 35376) [V]. EA's failure callback counts him,
  starts the drive, and the normal end follows [I].
- A teen whose `Wait` is queued but not yet running loses the Finished from `OnRouted`, because reasons are cleared at the start [V]. He
  then waits in the seat with nobody left to tell him [I]. So after the drive has ended, a teen still in `Wait` past the limit gets
  Finished again, once.
- Before anything of ours ends the call, check that no Sim has the police car as posture container or parent. If one does, hold.

Recommendation: build with these changes. A game run must show case a, case b with a late teen, and that every teen exists afterwards.

## Preflight, police car teens and review fixes: state at stop, 2026-12-31

Push: NOTHING pushed. 38f173fe94 adds only the `selftest-pure.txt` line for othersims-off; that check now runs and passes.
Preflight on it against the release-line parent `16563029c5^2`: 1 problem left, two parts in one self-check step:
- `tools/selftest/othersims/run.ts` passes alone but is FAIL under selftest-all: `SELFTEST-SCAN: ... listed folder 'mods/ts3fixes/src',
  outside its SCANS globs (tools/selftest-lock.ts)`. Needs its SCANS declaration widened, then rerun the preflight.
- `tools/selftest/unloaddesim/run.ts`: "SLOW claim not verified, runs as TIMING" (it passes; line 455 of selftest-pure.txt).
Against master: 402 problems, 401 of them regexCases of the release line's queues (none against `16563029c5^2`); not waived.

Part 2 (teens) and part 3: NOT BUILT, no code changed. Read so far, for the next agent (Steam 1.67 decompile):
- `PoliceSituation.PoliceCar` is a public `CarService` field; `CleanUp` destroys it. `InteractionQueue.RunningInteraction`,
  `HasInteractionOfType(Type)` and `Sim.AddExitReason` are public. `PoliceSituation.Wait`, `DriveToLotInServiceCar`, `GetInCarPassenger` too.
- Put "hold while any Sim has the police car as `Parent` or `Posture.Container`" in the kPolice branch of `OsHeldWhy`, after
  `HeldSimsCore.Police` returns null: `OsHeldLeave` asks it again, so it covers both police exits. `OsVisitExitEmpty`,
  `OsVisitSettle` path at CloudedOtherSimsVisitors.cs:143 and :286 also call `officer.Exit()`: they need the same test.
- The "tell" result: a pure function in HeldSimsCore (drive running: cancel it once; a teen with GetInCarPassenger queued: cancel
  only if running; drive still queued: nothing; else a teen in Wait: Finished once), called from `OsPtWhy` only when act, state
  BringTeensHome, past the limit, not household (add `p.Worker`), not seen, police not held back, car alive (destroyed car: hold).
  The done bits go in a per-call dictionary cleared by `OsHeldReset`. Switch: the lane's `kCloudedOtherSims`.
- Role hours: the `Stay.On` plan noted here was not used (a Sim that stops holding and holds again would keep the old time);
  see "Role hours" above.
- "docs/1043 G5" (CloudedOtherSimsVisitor.cs:142, CloudedOtherSimsRoleHours.cs:123): no G5 in 1043; the fact (a Task is never
  saved) is in this doc, "Takeover from the Lenovo", waitinglocals.

## Self-check fix round (2026-12-31)

- Fixed: savekept and saveaudit slices (stubs), 13 swap-audit rows (docs/242), fix-repro exemptions (not proven in game), realism rows, sweep-* block last in repros.json, selftest-all lists (othersims-mover, visitorclear, route-legs).
- Known red: cloudedcensus section 220.4, owned by the Lenovo (bugfix/cloudedcensus-red-1231); nothing changed here.
- No product code changed. No game run, no gate, not pushed.
- `selftest-all --self-check` ok at d7cd58e864. Next: gate on the head, then push.

## cloudedcensus pick, 2026-12-31: red, not pushed
- Picked 3a751fa7ae (tip of bugfix/cloudedcensus-red-1231) alone with `-x`. The branch itself is 267 commits ahead: do not merge it.
- worldquitreset 28/28 ok. pr-preflight `--base master --maintainer --no-prs`: no problems.
- cloudedcensus rc 1: `FAIL replay-isolation mutation anchor missing: one try around the replay` (run.ts:688). The picked
  run.ts:680 anchor holds `CrsEnter(lot);`, which comes from 29b619758b (page-in share) and is not in this branch.
  Likely fix (not tried): put the old anchor back, `int fail = 0;` followed by `CbReplayStep(`, as before the pick.

## Separate open work (not merged), both from merge-base 103244ba6e, both merge-clean (`git merge-tree`)
- test/othersims-harness-1231 586bc59ea5: 4 commits (7748e5aacf, 35a8397b72, ac2e7ef367, 586bc59ea5): tools/selftest-pure.txt,
  tools/selftest/othersimsbehave/{BehaveTest,Game,Ours}.cs and run.ts. No review result or gate note found.
- bugfix/othersims-dropleft-1231 1f06005c3c: the 4 above plus 0e2dddf2bf, 1f06005c3c: CloudedOtherSims.cs, CloudedOtherSimsRoleHours.cs,
  CloudedOtherSimsRoleHoursCore.cs, CloudedRecloudTrigger.cs, othersims, othersimsbehave and recloudtrigger tests, this doc.
  Its handoff names one review fix (scan cost bound); no final verdict or gate note found. Not run in game, new mutants not run.

## Code paths without a mutant (text check only, or none; none written or run)
- CloudedOtherSimsDeath.cs:103 carried or carrying Sim is held: othersims.
- CloudedOtherSimsDeath.cs:221 and :228-237 orphan urn (call, home test, rule or place): othersims (UrnEnd itself has unit cases).
- CloudedOtherSims.cs:84 a throwing ask answers kTied: othersims.
- CloudedVisitorClear.cs:524 kTied stops the base removal: othersims (visitorclear for behaviour).
- CloudedOtherSimsDeathTest.cs:24 and Instantiator.cs:1477 test switch gate, ships off: othersims.
- Switches-off changes of 41f6755ded (CloudedOppTarget.cs:47, CloudedRecloudNpcCancel.cs:55, DirectSave.cs:86,
  FarSimRebuild.cs:144, FarSimSearch.cs:328-479): othersims-off (its run.ts has no mutants).

## cloudedcensus anchor fixed, 2026-12-31
- run.ts:680 uses this branch's `CbReplayStep(` anchor again; whole cloudedcensus selftest PASS. This replaces "red, not pushed" above.
- JOIN holds 29b619758b and needs the `CrsEnter(lot);` anchor form from 3a751fa7ae: the fold must keep JOIN's version of that line.

## Gate prep: mutants and the game run, 2026-12-31

- Merged bugfix/othersims-dropleft-1231 @ 5046d8e792. Added mutants for the paths listed under "Code paths without a mutant":
  tied and throwing-ask behaviour in othersimsbehave (the stand-in `OsTiedAsk` can now tie or throw), text pins in othersims
  (death hold, orphan urn, death test switch, ships off), `--mutate` in othersims-off, one pin in visitorclear. The death and
  urn mutants are source pins only, not behaviour tests. No product bug found.
- Still without any selftest that names them: the cores CloudedGhostReturnCore, CloudedOtherSims{Butler,Death,Genie,Mummy,
  Pregnant,Role,Vehicle,Visitor}Core, ItemIdCore, SimRowsCore and native simrows.cpp, userdiag.cpp (some are covered through
  other names; not checked one by one).
- Not picked: 77b9bd2df5 (feature/clouding-steplimit-1231). Its pins require `FevPageHold` on the fill scan line, which lane 1
  does not have; cloudeds2 and cloudedtimestatue pass here without it. The fold with that branch needs it.

### What the game run must prove
- Everything under "A game run must show" above: each lot goes out, no script error, no Sim lost, household untouched.
- Step cost: steps in play are at most 200 ms. Lane 1 has no step timer. The `clouding-step: ms=... path=... state=play` line
  (steps over 50 ms, docs/handoff/clouding-steplimit-1231.md @ e759623f83 on feature/clouding-steplimit-1231) is not in this
  branch, so fold that branch in before the game run. The job key `stepLimit` is rejected by queue.ts today: do not use it.
- Queue: none exists for this lane. No queue file to name.

## Selftest fixes (2027-01-01)

- Committed: selftest-all / selftest-lock SCANS, oldframes allow list, waitinglocals plant, cloudedtwinslot and bornreview test fixes, proven-fixes set.
- `selftest-all.ts --failed` on these edits: 467 PASS, 0 FAIL (oldframes SCANS glob was the last red).
- Open: full incremental `selftest-all.ts` on the new head (lane stamp), then gate-check from the main checkout. Native selftest not rerun for this commit.

## Gate failure triage on aa227bfb05 (2027-01-01, doc only, no code or queue changed)

- Dropped merge sides (12, merges ec46971188, 97770ffdcd, a9759a70db): all replaced on purpose, none lost. [verified, diffs]
- regexCases (401 of 402 preflight problems): queue-level cases that no job's log rules name. Known class
  (docs/handoff/regexcases-gap-1204.md: copied suite case lists in reruns and subsets); the queue files count as changed against
  master, so the rule applies to them. 73 of the 401 strings appear in the jobs or their repro entries (repro step regexes,
  which `queueRegexGaps` does not count), 328 do not. No job-level gap. Open: add the rule to the job or drop the case, per
  queue (36 files). Nothing deleted, check unchanged.
- SLOW claim (3 scripts): master gives the same static hits and the same selftest-pure.txt rows. Not from this branch. [verified]
- Household warnings (7): no new fault. RecloudTrigger:1082 is log text; apex-test.h and selftest.cpp (2) are test fakes;
  SpotEdgeMemo:180 is a test-only arm; OtherSimsTied:86 keeps household-targeted Sims from de-sim; LineSwitch:314 is as on
  master. Seen on master, unchanged: the gym group of UnseenSkipCore.InScope never applies to household Sims (docs/1024 says
  throttles apply to all).
- No selftest (11): CloudedGhostReturnCore, CloudedOtherSims{Butler,Death,Genie,Mummy,Pregnant,Role,Vehicle,Visitor}Core,
  ItemIdCore, SimRowsCore. None added.
- Queue dry-runs (no game queue planned here): time-limit (18 queues) is a static sum of allowed waits against timeoutMin, not
  a busy PC; pending-ledger (6) needs ledger commit values; fix-missing needs a repin; resort-guests lacks its builds in this
  worktree; retry-refs-1231-steam167 has agentPackage "OPEN"; also wait-progress, dead-switch, count-zero, ini-diff rows.
- Not merged here: 9c47cf0e88 (release queues with the recloud trigger on; release-4-saveown-ea lacks its recloud-auto rule)
  and release head c82f279ec4.
- For the merger at the fold: full selftest with timing, mutants and mutation records, builds.json row, ledger commits,
  queue repins, ts3-rule-reviewer on the head.

## Queue repair (2027-01-01)
Done: timeoutMin raised (3f6825268d); 397 copied regexCases cleared, 41 step cases moved to repro entries (d86a4bf1e6). No job rule restored: every rule missing from a rerun was replaced or dropped on purpose, or its job is not in that queue.
Not checked: whether a repro step rule was ever lost from repros.json (the history scan did not finish).
Open:
- 4 regexCases: visitorclear oldwindow (clouded-visited-lots-1228a-rerun11), 2 world_file (reload-world-1229: no rule found), ACCESS_VIOLATION (expectCrash is not counted by the check).
- 6 ledger rows without a commit value: not looked into.
- Missing builds, repin, dead-switch, wait-progress, count-zero, ini-diff, retry-refs agentPackage OPEN: merger or builder.
