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
OPEN: run the native selftest to the end (selftest.cpp and played.cpp changed). Untracked native/ts3native/othersims-port-1231-out left in place.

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
Run to the end: rc 1, assertion !has("bedbit 0") at native/ts3native/played-test.h:363. Not fixed, not compared with the base.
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
