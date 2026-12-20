# Save stack check: handoff (2026-12-20), branch feature/save-stack-check-1220 (from 0dca702760)

Built: steps 1 and 2. Type rule in docs/51 section 872 (value types pass, classes/closures/delegates/enumerators/generics-of-ours refused). `tools/waiting-hook-locals.ts` now DISCOVERS: every caller of an `*Orig` method (1990 methods) plus our methods above them (2051 checked); checks locals, arguments, `this`, and the evaluation stack at every call (simulated, handlers seeded). Planted fixture `tools/selftest/waitinglocals/Planted.cs`: nine offender kinds found, clean/allowed/not-a-hook pass, an allow line without a proof or a stale one fails. Wired through the existing `tools/selftest/waitinglocals/run.ts` (selftest-all entry unchanged).
Also changed: `tools/managed-callgraph.ts` (3 exports appended: callSig, baseName, fieldTokType). Not a game-run file; merges any time.

Ratchet: `known-offenders.txt` lists the 250 methods (321 findings) with an open finding on Steam 1.67 base. The selftest fails for any method not in it; fix a method, delete its line. `node tools/waiting-hook-locals.ts <Ts3Fixes.dll> --allow tools/selftest/waitinglocals/waiting-hooks.txt --discover` shows all. Allowed (cannot sleep) = a line in waiting-hooks.txt with a proof after #.
Confirmed: `Fixes::TcRoute` clean. Open: `BuRouteHook` (9 methods flagged), `LdsQueueHook.WaitHook`, `MtHooks` (10), `RefTableHook` (5), `RouteBackoffHook` (4), `HcTailHook`/`HcInstHook` (4 each), RhHh* hooks, IpSimHook/IpInstHook, BChHook, 19 static `Fixes::` helpers. Many are probably hooks that cannot sleep: triage = prove (allow line) or fix with the rc4 pattern (static keyed by Sim id, lookup tolerates "not there").

NOT done (context cap): step 3 triage and fixes, step 5 build/register/gate. No push-gate run, no builds.json entry. Next agent: triage the top hooks above, shrink known-offenders.txt, build Steam 1.67 (`node tools/setup/build-fixes.ts`), register `<kind>.save-stack-check-1220`, selftest-all --failed, gate-check at the final tip (low priority, respect the lock).
Limit: declared types only (I-872-6); frames that sleep without an Orig call (our helper calling a game method that waits) are not discovered.

## Agent 2 (2026-12-20): read-only pass, context cap hit before any code; design for the sleep triage (nothing built, no gate)
Facts found [verified = read in this tree]:
- This branch is a descendant of `bugfix/unsavable-frames-rc4-1220` @4371adab53 (`git merge-base --is-ancestor` true; chain rc4 -> save-stack-root-fix 0dca702760 -> this). It already holds every rc4 fix (SeatClash, NpPass, TcRoute/CcPlan, SwePortalHook, VenuePickHook). Merge order: rc4, then root-fix, then this (linear, no conflict expected). Do not fix those again.
- Callgraph index exists: `game-copy/analysis/callgraph/index.json` (36 MB; `Index` type exported; records `k` id, `c` = [target, kindIdx] pairs, `ic`, `a` <0 = unresolved stub). Library mode of `tools/managed-callgraph.ts` works (`virtualTargets(decl).ea` = overrides incl. interface impls; BCL-declared virtuals are NOT expanded by design, docs/103: treat as no-sleep [inferred]). Yield markers there: `YIELD_IC` (Simulator_SleepImpl, SetYieldingDisabled, SACS_AcquireDriverImpl, GameUtils_WaitFor*, StartupYield, OnlineFeaturesHost_WaitForDownload) and `YIELD_M` (Simulator::Sleep/Yield*, StateMachineClient::RequestState). Add `World_WaitForDetailedLots`. Index kinds: call, cv, virt, iface, ifaceN, newobj, dlg, dinv, cons.
- Orig stub -> game method map: every hook is installed by `Fixes.Patch(typeof(Target), "Method", Type[] args, typeof(Hook), "RouteHook", "RouteOrig")` (Fixes.cs:3954; 1463 call sites). Read it from IL: in each caller of `Fixes::Patch(`, collect `ldtoken` types (first = target, last = hook) and `ldstr`s (first = method name, last two = hook method, stub) since the previous call; key = `<hook type>::<stub name>`; target methods = all index methods `<Target>::<name>(` (all overloads, conservative). A hook without a resolvable row = unknown.
- Prior art: `docs/data/swap-stack-audit.csv` (1786 rows: hook, target, yields yes/no/?, proof path, action); cross-check the new tool against column `yields`. docs/1016 section 17 (157 hooks "open, strong path"); section 639 claims BuRouteHook.RouteHook and LdsQueueHook.WaitHook "hold only game types" but the new discovery finds locals of our classes in their helpers (RouteBlocked, RouteUse, RouteReach, rules): trust the tool.
- Frequency data: none per hook in the repo (savestackdump runs: docs/data/results/2026-12-14-queue-save-stackmap-1214-ea.ea-laptop.md has the one EA-laptop dump; read it for hook names on real stacks). Use it first for rank; else rank by wrapped method family (Route.DoRoute/Plan, SimQueue.WaitForTurn, interaction Run: long waits first) [inferred].

Plan for the tool `tools/waiting-hook-sleep.ts` (new file, imports `check/inspect/discoverSet/callSites` from waiting-hook-locals.ts, `methodLocals/decodeAll/tokenText` from managed-callgraph.ts):
1. Per finding the held-across calls: stack finding = that call (`Finding.at`); local = calls inside [first, last] IL access of every slot of that type (ldloc/stloc/ldloca incl. 0x06-0x0d macros); arg and this = every call in the method.
2. Per call: Orig stub -> mapped game targets; own method -> recursion over its calls (cycle = no); game callee -> BFS over the index (virt/iface/cons expand with `virtualTargets`, follow `dlg` edges, game-code `dinv` or unresolved stub = unknown, YIELD tag = yes with the witness path); `System.*` callee = no; unresolved lookup = unknown.
3. Class per finding: yes if any call yes, else unknown if any unknown, else no (including "no call in live range"). Print counts (can sleep / cannot with proof / unknown) per finding and per method.
4. `--emit-allow`: for each "no" method write `allow <method id> <type> # no-sleep <sha1 of callee list + closure sizes>: <one-line reason>` into waiting-hooks.txt; add to `tools/selftest/waitinglocals/run.ts` a verify step recomputing the hash from the real DLL (skip with a printed note when the callgraph index is absent). Remove the allowed methods from known-offenders.txt.
5. Rank the "yes" methods; fix the top group with the rc4 pattern (bool or id in the frame, static table keyed by Sim id, look up again after the call). More than ~15 methods: top group complete, rest as a list in this handoff.
6. Then: `node tools/setup/build-fixes.ts`, register `<kind>.save-stack-check-1220` in builds.json (builds.ts register, lineage release-v036), `node tools/selftest-all.ts` then `--failed`, queue `srm3-fixarm`-style (30 saves, srm3-scan.ts) NOT armed (the detector branch feature/save-fail-detector-1220 merges first), gate-check.
Merging with the other save branches: rc4 fix (bugfix/unsavable-frames-rc4-1220) is an ancestor of this branch, so merge it first or take this branch alone; the detector branch touches the runtime (save-fail-detector) and shares only docs/index files with this one.
No processes of mine are running.

## Agent 3 (2026-12-20): sleep triage built (tools/waiting-hook-sleep.ts)
Counts on Steam 1.67 base DLL (321 findings, 250 methods): findings can sleep 132, unknown 36, proven cannot sleep 153; methods can sleep 118, unknown 32, cannot 100. The 100 methods got 118 allow lines in waiting-hooks.txt (`# no-sleep <hash>: reason`); known-offenders.txt is now 150 methods (all of 100 removed). run.ts recomputes every proof from the real DLL plus the callgraph index and fails a stale one; skipped with a note when the index is absent. Planted cases (direct sleep, sleep through an override, no sleep, unresolved call) run on a synthetic callgraph in run.ts; selftest `node tools/selftest/waitinglocals/run.ts` passes.
Method: `node tools/waiting-hook-sleep.ts <Ts3Fixes.dll> [--report f.json] [--emit-allow] [--csv-check] [--no-dlg]` (run from the repo root, needs game-copy). Stub -> game method from the Fixes.Patch IL (1556 stubs; same-name overloads merge, conservative). Over-approximations [inferred]: virtual calls enter every game override (CHA), so a witness with `..N` hops (names like get_FullName, Dispose) is "may sleep", not proven; marked `yes` without `*` below. `yes*` = short witness (at most 5 hops, no elision), credible: 29 methods.
Cross-check vs swap-stack-audit.csv `yields` (1786 rows, 392 unmapped): 1345 agree (49 disagree with delegate edges followed, 20 without them via --no-dlg). Settled by reading the callgraph edges: (a) csv no / tool yes, e.g. ApplyLightsToWorld, SpiceHitFire: only a delegate CREATION edge (alarm or listener callback, runs later) reaches the sleep, so csv is right and --no-dlg agrees; the remaining 12 csv-no/tool-yes are CHA depth (the csv used a narrower override rule). (b) csv yes / tool no: the 8 CbSaveHook rows: the sleep is in the hook body (CbSaveFlush), not the patched game method, so the stub check cannot see it; not a disagreement. (c) BSpDensityHook.AddHook: two overloads share the stub name, merged. Finding classes are identical with and without dlg edges (132/36/153).
Not done: no hook fixed, no build, no queue. Next: fix by the table (rc4 pattern: id in the frame, static table keyed by Sim id, look up again after the call; Enumerator locals: index loop or do the call outside the foreach), then rebuild and delete the fixed lines from known-offenders.txt.

### Remaining methods, ranked (yes* credible first; route/queue/wait/lock families first; unknown last)
| # | class | method | held type | smallest fix |
|---|---|---|---|---|
| 1 | yes* | Fixes+BSpTryHook::TryHook | List`1+Enumerator<Sims3.Gameplay.StoryProgression.StoryAction> | index loop over a copied array/ids, or do the sleeping call outside the foreach |
| 2 | yes* | Fixes+BuRouteHook::RouteSnap | Fixes+WhsCase | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 3 | yes* | Fixes+BuRouteHook::RouteReach2 | Fixes+ReachResult | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 4 | yes* | Fixes+RhHhOppHook::ReqHook | List`1<Ts3Fixes.Fixes+RhHhLent> | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 5 | yes* | Fixes+RhHhOppMgrHook::SetupHook | List`1<Ts3Fixes.Fixes+RhHhLent> | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 6 | yes* | Fixes+VisitCommunityLotHook::RunHook | Fixes+VwfTrip | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 7 | yes* | Fixes+FwShowerHook::Hook | Fixes+FwEntry | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 8 | yes* | Fixes+HbwHook::WaitHook | Fixes+HbwWait | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 9 | yes* | Fixes+IpAgeHook::PreHook | Fixes+IpEv | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 10 | yes* | Fixes+MvfModelHook::ApplyHook | Fixes+MvfCtx | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 11 | yes* | Fixes+PenPickHook::Hook | Fixes+PenPickHook+<>c__DisplayClass3af | static method + static table keyed by Sim id |
| 12 | yes* | Fixes+PenWkPickHook::Hook | Fixes+PenWkPickHook+<>c__DisplayClass3bd | static method + static table keyed by Sim id |
| 13 | yes* | Fixes+VehicleLegHook::PerformActionHook | Fixes+CtDrive | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 14 | yes* | Fixes+ScPushHook::PushHook_v035 | Fixes+ScRun | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 15 | yes* | Fixes+SclHook::DisposeHook | List`1+Enumerator<Sims3.UI.WindowBase> | index loop over a copied array/ids, or do the sleeping call outside the foreach |
| 16 | yes* | Fixes+SyncWaitHook::WaitFixes | Fixes+SwStat | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 17 | yes* | Fixes+SwePortalHook::StartHook_v035 | Fixes+SwePortalHook+<>c__DisplayClass3db | static method + static table keyed by Sim id |
| 18 | yes* | Fixes+ErrorTrapSpreadHook::CheckHook | Fixes+ErrorTrapSpreadHook+<>c__DisplayClass3a6 | static method + static table keyed by Sim id |
| 19 | yes* | Fixes+IpSimHook::StartHook | Fixes+IpEv | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 20 | yes | Fixes+BSpCollectHook::CollectHook | List`1+Enumerator<Sims3.Gameplay.CAS.Household>; List`1+Enumerator<Sims3.Gameplay.StoryProgression.Demographics+Demograp | index loop over a copied array/ids, or do the sleeping call outside the foreach |
| 21 | yes | Fixes::SemRoutable | Fixes+SemLot; Fixes+SemEntry | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 22 | yes | Fixes+BuRouteHook::RouteUse | Fixes+WhsCase; Fixes+BuCase | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 23 | yes | Fixes+BuRouteHook::RouteUse_v034 | Fixes+WhsCase; Fixes+BuCase | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 24 | yes | Fixes+RhHook::FixHook | List`1<Ts3Fixes.Fixes+RhHhMask>; Fixes+RhHeld | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 25 | yes | Fixes+BEp4FdHook::ProcHook | List`1+Enumerator<ulong>; List`1+Enumerator<Sims3.Gameplay.CAS.SimDescription> | index loop over a copied array/ids, or do the sleeping call outside the foreach |
| 26 | yes* | Fixes::FibLive | List`1+Enumerator<Sims3.SimIFace.Vector3> | index loop over a copied array/ids, or do the sleeping call outside the foreach |
| 27 | yes | Fixes+AutEnvHook::EnvRun | Fixes+EnvRes | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 28 | yes | Fixes+AutBcastHook::RadiusHook | Fixes+BcRes | index loop over a copied array/ids, or do the sleeping call outside the foreach |
| 29 | yes | Fixes+B13SsHook::LoopHook | List`1+Enumerator<Sims3.Gameplay.CAS.SimDescription> | index loop over a copied array/ids, or do the sleeping call outside the foreach |
| 30 | yes | Fixes+BuRouteHook::RouteJig | Fixes+SjcCase | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 31 | yes | Fixes+BuRouteHook::RouteReach | Fixes+RuCase | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 32 | yes | Fixes+BuRouteHook::RouteView | Fixes+VlCase | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 33 | yes | Fixes+BuRouteHook::RouteSocial | Fixes+SrCase | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 34 | yes | Fixes+BuRouteHook::RouteStuck | Fixes+UnCase | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 35 | yes | Fixes+BkRouteHook::RouteHook | Fixes+BkCase | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 36 | yes | Fixes+MtHooks::AddrHook | Fixes+MtRec | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 37 | yes | Fixes+RhHhCareerHook::HolidayHook | List`1<Ts3Fixes.Fixes+RhHhLent> | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 38 | yes | Fixes+RhHhCareerHook::LeaveHook | List`1<Ts3Fixes.Fixes+RhHhLent> | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 39 | yes | Fixes+CtsHook::BuildHook | Dictionary`2+Enumerator<ulong,uint> | index loop over a copied array/ids, or do the sleeping call outside the foreach |
| 40 | yes | Fixes+DqHook::OwnerHook | List`1+Enumerator<Sims3.Gameplay.ActiveCareer.ActiveCareers.DaycareChildManager> | index loop over a copied array/ids, or do the sleeping call outside the foreach |
| 41 | yes | Fixes+VacBackHook::BackHook | List`1+Enumerator<ulong> | index loop over a copied array/ids, or do the sleeping call outside the foreach |
| 42 | yes | Fixes+ElrHook::ResetHook | List`1+Enumerator<Sims3.Gameplay.Actors.Sim> | index loop over a copied array/ids, or do the sleeping call outside the foreach |
| 43 | yes* | Fixes+EskSkipHook::SkipHook | Fixes+EskArm | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 44 | yes | Fixes+BEgHook::PlayHook | IEnumerator`1<Sims3.Gameplay.Actors.Sim> | index loop over a copied array/ids, or do the sleeping call outside the foreach |
| 45 | yes | Fixes+BCtHook::ValidHook | IEnumerator`1<Sims3.Gameplay.Actors.Sim> | index loop over a copied array/ids, or do the sleeping call outside the foreach |
| 46 | yes* | Fixes+BChHook::AllHook | List`1+Enumerator<Sims3.Gameplay.Abstracts.GameObject> | index loop over a copied array/ids, or do the sleeping call outside the foreach |
| 47 | yes* | Fixes+FdkJobHook::CleanHook | Dictionary`2<Sims3.Gameplay.Abstracts.Door,Ts3Fixes.FdkState> | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 48 | yes* | Fixes+FwDjHook::Hook | Fixes+FwEntry | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 49 | yes | Fixes+HcInstHook::InstHook | Fixes+HcRst | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 50 | yes* | Fixes+HcInstHook::SafeHook | Fixes+HcRst | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 51 | yes* | Fixes+HcTailHook::SelHook | Fixes+HcRst | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 52 | yes | Fixes+WildHerdMotherHook::FindHook | List`1+Enumerator<ulong> | index loop over a copied array/ids, or do the sleeping call outside the foreach |
| 53 | yes | Fixes+IpInstHook::InstHook | Fixes+IpEv | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 54 | yes | Fixes+IpInstHook::LotHook | Fixes+IpEv | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 55 | yes | Fixes+IpInstHook::OffHook | Fixes+IpEv | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 56 | yes* | Fixes+IpSimHook::CreHook | Fixes+IpEv | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 57 | yes | Fixes+MbRunHook::RunHook | Fixes+MbCase | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 58 | yes | Fixes+OjsRhHook::WaitHook | Fixes+OjsRhWait | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 59 | yes | Fixes+OjsServeHook::GrabHook | Fixes+OjsServe | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 60 | yes* | Fixes+PeBreakHook::CleanupHook | Fixes+PeLock | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 61 | yes | Fixes+RheEnterHook::EnterHook | Fixes+RheEnterHook+<>c__DisplayClass3c8 | static method + static table keyed by Sim id |
| 62 | yes | Fixes+LdsQueueHook::WaitHook | Fixes+LswWait | index loop over a copied array/ids, or do the sleeping call outside the foreach |
| 63 | yes* | Fixes+SpkPlaceHook::PlaceHook | Fixes+SpkState | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 64 | yes | Fixes+SwCheckHook::CheckHook | Fixes+SwStat | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 65 | yes | Fixes+TakeARiskHook::Hook | List`1+Enumerator<Sims3.Gameplay.CAS.SimDescription> | index loop over a copied array/ids, or do the sleeping call outside the foreach |
| 66 | yes | Fixes+TrvDeedsHook::DeedsHook | List`1+Enumerator<Sims3.Gameplay.RealEstate.PropertyData> | index loop over a copied array/ids, or do the sleeping call outside the foreach |
| 67 | yes | Fixes+VlFrankHook::CleanupHook | Fixes+VlFrankHook+<>c__DisplayClass3f2 | static method + static table keyed by Sim id |
| 68 | yes | Fixes+VenueScoreHook::ScoreHook | Fixes+VmLot | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 69 | yes | Fixes+WeddingCleanupHook::CleanUpHook | List`1+Enumerator<System.Collections.Generic.KeyValuePair`2<int,Sims3.Gameplay.Actors.Sim>> | index loop over a copied array/ids, or do the sleeping call outside the foreach |
| 70 | yes | Fixes+W86MgrHook::DestroyedHook | Fixes+W86Gone | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 71 | yes | Fixes::DirectB14 | Fixes+LiveSearch | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 72 | yes | Fixes::StuckCheckDrain | Fixes+StuckCheck | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 73 | yes | Fixes+RouteBackoffHook::UfPre | Fixes+UfGhostLine | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 74 | yes | Fixes+RouteBackoffHook::UfArrive | Fixes+UfGhostLine | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 75 | yes | Fixes+RouteBackoffHook::UfGhostCut | Fixes+UfGhostLine | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 76 | yes | Fixes+RoutableCacheHook::RoutableCheck | Fixes+SpotVerdicts | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 77 | yes | Fixes::SmMap | Fixes+SmSave | index loop over a copied array/ids, or do the sleeping call outside the foreach |
| 78 | yes | Fixes+RouteBackoffHook::LfsAfterPlan | Fixes+LfsCase | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 79 | yes | Fixes+WildflowerTaskHook::GrowHook | Fixes+WildflowerTaskHook+<>c__DisplayClass3d4; Fixes+WildflowerTaskHook+<>c__DisplayClass3d1; Fixes+WildflowerTaskHook+< | static method + static table keyed by Sim id |
| 80 | yes | Fixes::LiveMeta | Fixes+LiveSearch; AutLiveCore+Heap | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 81 | yes | Fixes+CasHairHook::PopulateHook | Fixes+HairFill | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 82 | yes | Fixes+BChHook::CrystalHook | List`1+Enumerator<Sims3.Gameplay.InventoryItem> | index loop over a copied array/ids, or do the sleeping call outside the foreach |
| 83 | yes | Fixes+IpFootHook::EnableHook | Fixes+IpEv | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 84 | yes | Fixes+IpFootHook::ForceHook | Fixes+IpEv | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 85 | yes | Fixes::SgStart | System.Collections.IEnumerator | index loop over a copied array/ids, or do the sleeping call outside the foreach |
| 86 | unknown | Fixes+IndoorPositionsHook::IndoorHook | List`1+Enumerator<Sims3.Gameplay.Abstracts.GameObject> | index loop over a copied array/ids, or do the sleeping call outside the foreach |
| 87 | yes | Fixes+BHhCleanupHook::CleanupHook | List`1+Enumerator<Sims3.Gameplay.CAS.Household>; List`1+Enumerator<Sims3.Gameplay.CAS.SimDescription> | index loop over a copied array/ids, or do the sleeping call outside the foreach |
| 88 | yes | Fixes+BCpHook::CancelHook | IEnumerator`1<Sims3.Gameplay.Interactions.InteractionInstance>; List`1+Enumerator<ulong> | index loop over a copied array/ids, or do the sleeping call outside the foreach |
| 89 | yes | Fixes+PenSocialHook::Hook | Fixes+PenPred; Fixes+PenSocialHook+<>c__DisplayClass3b9 | static method + static table keyed by Sim id |
| 90 | yes | Fixes+SraHook::ResetHook | Fixes+SraHook+<>c__DisplayClass3d8; List`1+Enumerator<Sims3.Gameplay.Utilities.AlarmHandle> | index loop over a copied array/ids, or do the sleeping call outside the foreach |
| 91 | yes | Fixes::LiveB14 | Fixes+LiveSearch | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 92 | yes | Fixes::B14Timed | Fixes+LiveSearch | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 93 | yes | Fixes::RhqStations | List`1<Ts3Fixes.Fixes+RhqRec> | index loop over a copied array/ids, or do the sleeping call outside the foreach |
| 94 | yes | Fixes+AutB14Hook::B14Hook | Fixes+LiveSearch | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 95 | yes | Fixes+BErHook::ResetHook | List`1+Enumerator<Sims3.Gameplay.Actors.Sim> | index loop over a copied array/ids, or do the sleeping call outside the foreach |
| 96 | yes | Fixes+BsDownHook::AddHook | List`1+Enumerator<Sims3.Gameplay.Utilities.AlarmHandle> | index loop over a copied array/ids, or do the sleeping call outside the foreach |
| 97 | yes | Fixes+FarthestLotHook::FarthestHook | Fixes+FarthestLotHook+Entry; Fixes+FarthestLotHook+<>c__DisplayClass38f | index loop over a copied array/ids, or do the sleeping call outside the foreach |
| 98 | yes | Fixes+CbHooks::ChooseLotHook | List`1+Enumerator<Sims3.Gameplay.Core.Lot> | index loop over a copied array/ids, or do the sleeping call outside the foreach |
| 99 | yes | Fixes+RhHhSimHook::WorklotHook | List`1<Ts3Fixes.Fixes+RhHhLent> | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 100 | yes | Fixes+RhHhSimHook::GradHook | List`1<Ts3Fixes.Fixes+RhHhLent> | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 101 | yes | Fixes+RhHhStaticHooks::GradHook | List`1<Ts3Fixes.Fixes+RhHhLent> | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 102 | yes | Fixes+RhHhSchoolLeaveHook::LeaveHook | List`1<Ts3Fixes.Fixes+RhHhLent> | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 103 | yes | Fixes+RhHhManagerHook::JobHook | List`1<Ts3Fixes.Fixes+RhHhLent> | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 104 | yes | Fixes+RhHhManagerHook::SchoolHook | List`1<Ts3Fixes.Fixes+RhHhLent> | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 105 | yes | Fixes+RhqHelperHook::ClosestHook | List`1<Ts3Fixes.Fixes+RhqRec> | index loop over a copied array/ids, or do the sleeping call outside the foreach |
| 106 | yes | Fixes+CwtHook::PassHook | List`1+Enumerator<ulong> | index loop over a copied array/ids, or do the sleeping call outside the foreach |
| 107 | yes | Fixes+CwtHook::PickHook | System.Collections.IEnumerator | index loop over a copied array/ids, or do the sleeping call outside the foreach |
| 108 | yes | Fixes+CareerSkillNullHook::GiveHook | List`1+Enumerator<Sims3.Gameplay.Careers.PerfMetric> | index loop over a copied array/ids, or do the sleeping call outside the foreach |
| 109 | yes | Fixes+VacTripHook::DeletedHook | Fixes+VacTripHook+<>c__DisplayClass3a3 | static method + static table keyed by Sim id |
| 110 | yes | Fixes+BChHook::TypeHook | List`1+Enumerator<Sims3.Gameplay.InventoryItem> | index loop over a copied array/ids, or do the sleeping call outside the foreach |
| 111 | yes | Fixes+BEp2BaArenaHook::PickHook | Fixes+BaChoice | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 112 | yes | Fixes+BEp4FrHook::RunHook | List`1+Enumerator<Sims3.Gameplay.Objects.TombObjects.FragmentedObject> | index loop over a copied array/ids, or do the sleeping call outside the foreach |
| 113 | yes | Fixes+IpSimHook::InitHook | Fixes+IpEv | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 114 | yes | Fixes+PenPlayingHook::Hook | Fixes+PenPlayingHook+<>c__DisplayClass3b3 | static method + static table keyed by Sim id |
| 115 | yes | Fixes+PrivacyShooHook::InitHook | Fixes+PvState | static method + static table keyed by Sim id |
| 116 | yes | Fixes+RrsHook::RemoveHook | Dictionary`2+Enumerator<Sims3.Gameplay.CAS.SimDescription,System.Collections.Generic.Dictionary`2<Sims3.Gameplay.CAS.Sim | index loop over a copied array/ids, or do the sleeping call outside the foreach |
| 117 | yes | Fixes+PhoneGiveHook::GiveHook | List`1+Enumerator<Sims3.Gameplay.Controllers.IPhoneCell> | index loop over a copied array/ids, or do the sleeping call outside the foreach |
| 118 | yes | Fixes+SreFunAfterHook::AfterHook | Fixes+SreSnap | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 119 | yes | Fixes+LotCleanupHook::CleanHook | Fixes+LotCleanupHook+<>c__DisplayClass39d | index loop over a copied array/ids, or do the sleeping call outside the foreach |
| 120 | unknown | Fixes::NcTiming | FadingSubsetMemo | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 121 | unknown | Fixes+AutScoreHook::ScoreHook | Fixes+LiveSearch | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 122 | unknown | Fixes+BBsHook::StartHook | System.Predicate`1<ulong>; List`1+Enumerator<ulong> | index loop over a copied array/ids, or do the sleeping call outside the foreach |
| 123 | unknown | Fixes+BSpOccultHook::OccultHook | Fixes+BSpOccultHook+<>c__DisplayClass36b | static method + static table keyed by Sim id |
| 124 | unknown | Fixes+BDgHook::ScheduleHook | Fixes+DgShouldFn; IEnumerator`1<Sims3.Gameplay.ActorSystems.BuffInstance> | index loop over a copied array/ids, or do the sleeping call outside the foreach |
| 125 | unknown | Fixes+ClassDBHook::GetClassHook | TypeCache | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 126 | unknown | Fixes+CasMakeupHook::PopulateHook | Fixes+MakeupFill | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 127 | unknown | Fixes+MtHooks::AlwaysHook | Fixes+MtRec | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 128 | unknown | Fixes+RhHhCarMenuHook::AddHook | List`1<Ts3Fixes.Fixes+RhHhLent> | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 129 | unknown | Fixes+CtsHook::GuidHook | Dictionary`2+Enumerator<ulong,uint> | index loop over a copied array/ids, or do the sleeping call outside the foreach |
| 130 | unknown | Fixes+CmfHook::RemoveHook | CmfPlan`1<Sims3.Gameplay.Autonomy.InteractionObjectPair> | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 131 | unknown | Fixes+DecayHook::RunHook | Fixes+DecayHook+<>c__DisplayClass3a0 | static method + static table keyed by Sim id |
| 132 | unknown | Fixes+BEp2BaHook::AfterHook | Fixes+BaChoice | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 133 | unknown | Fixes+FwOvenHook::Hook | Fixes+FwEntry | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 134 | unknown | Fixes+FwPingHook::Hook | Fixes+FwEntry | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 135 | unknown | Fixes+FwTattooHook::Hook | Fixes+FwEntry | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 136 | unknown | Fixes+HcOnPerformHook::PerformHook | Fixes+HcRst | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 137 | unknown | Fixes+HcInstHook::RetryHook | Fixes+HcRst | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 138 | unknown | Fixes+HcTailHook::SkillHook | Fixes+HcRst | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 139 | unknown | Fixes+HcTailHook::RoleHook | Fixes+HcRst | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 140 | unknown | Fixes+HcTailHook::UiHook | Fixes+HcRst | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 141 | unknown | Fixes+HcProtectHook::DisposeHook | Fixes+HcRst | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 142 | unknown | Fixes+ResetInUseHook::ResetHook | List`1+Enumerator<Sims3.Gameplay.Interfaces.IGameObject> | index loop over a copied array/ids, or do the sleeping call outside the foreach |
| 143 | unknown | Fixes+RefTableHook::ItemHook | FastRefTable | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 144 | unknown | Fixes+RefTableHook::ClearHook | FastRefTable | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 145 | unknown | Fixes+RefTableHook::TryGetValueHook | FastRefTable | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 146 | unknown | Fixes+RefTableHook::TryAddHook | FastRefTable | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 147 | unknown | Fixes+RefTableHook::AddHook | FastRefTable | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 148 | unknown | Fixes+SnOneHook::WriteHook | System.Delegate | static method + static table keyed by Sim id |
| 149 | unknown | Fixes+SmWriteHook::WriteHook | Fixes+SmSave; Sims3.SimIFace.IPersistWriter|Ts3Fixes.Fixes+SmWriter | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
| 150 | unknown | Fixes+MotiveBarHook::UpdateHook | Fixes+MotiveBarState | hold an id/bool in the frame; keep the object in a static table keyed by Sim id, look it up again after the call (rc4 pattern) |
