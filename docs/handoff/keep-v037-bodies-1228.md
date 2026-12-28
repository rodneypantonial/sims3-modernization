# keep-v037-bodies-1228 (bugfix/keep-v037-bodies-1228, from ef909e57f, not merged, not pushed)

Done: merged oldframes v0.3.7 base (74157c74f); kept released v0.3.7 bodies as _v037 for BDlHook.RemoveHook, DoorGenHouseholdHook.AddHook, BDvHook.DisposeHook, CbLotHook.MoveInHook/MoveOutHook, DrPlDestroyHook.DestroyHook; hookbodies compares v0.3.5, v0.3.6, v0.3.7 and fails on an unlisted release tag; four #locals@v0.3.7 lines (false matches, checked).

Notes [verified by source comparison]: the old copies call only helpers that exist with the same signature. CbFirst changed (more thorough page-in) and is correct to call; The copies skip what HEAD added around the call (FsnTouch, UdHouseGone, MgLot/HlPageSync/RsMoveIn, destroy diagnostics), as the released body did.
Left out: LsfGhostHook.GhostHook. Its released IL equals BfxSingedHook.AddHook of v0.3.5, v0.3.6 and v0.3.7, so a copy makes a dropped BfxSinged frame resume in GhostHook_v037 (oldframes FAIL, 1 per base). A save asleep in GhostHook restarts once and LsfMarry (ghost made marriageable) is skipped; it needs its own v0.3.7 acceptance line.
Seen, not changed: DoorGenHouseholdHook.AddHook at HEAD calls FsnTouch twice.

## Open: hookbodies still FAILs for v0.3.7 on 93 methods (Rodney is asked; nothing added to allow.txt)

### Proposed lines, restart accepted for v0.3.6 on 2026-12-26 (41)
```
BSpAcquireHook.AcquireHook@v0.3.7  restart once accepted, Rodney <date>
MtHooks.ResetHook@v0.3.7  restart once accepted, Rodney <date>
MtHooks.TargetHook@v0.3.7  restart once accepted, Rodney <date>
MtHooks.AddrHook@v0.3.7  restart once accepted, Rodney <date>
MtHooks.IconHook@v0.3.7  restart once accepted, Rodney <date>
MtHooks.IconsHook@v0.3.7  restart once accepted, Rodney <date>
MtHooks.WinHook@v0.3.7  restart once accepted, Rodney <date>
MtShellHooks.NameHook@v0.3.7  restart once accepted, Rodney <date>
MtShellHooks.AddrHook@v0.3.7  restart once accepted, Rodney <date>
MtShellHooks.HoursHook@v0.3.7  restart once accepted, Rodney <date>
RhHhSchoolHook.AssignHook@v0.3.7  restart once accepted, Rodney <date>
RhHhOfficeHook.OfficeHook@v0.3.7  restart once accepted, Rodney <date>
RhHhSimHook.LocHook@v0.3.7  restart once accepted, Rodney <date>
RhHhSimHook.WorklotHook@v0.3.7  restart once accepted, Rodney <date>
RhHhSimHook.GradHook@v0.3.7  restart once accepted, Rodney <date>
RhHhStaticHooks.GradHook@v0.3.7  restart once accepted, Rodney <date>
RhHhOppHook.ReqHook@v0.3.7  restart once accepted, Rodney <date>
RhHhOppMgrHook.SetupHook@v0.3.7  restart once accepted, Rodney <date>
RhHhOppMgrHook.TargetHook@v0.3.7  restart once accepted, Rodney <date>
RhHhOppMgrHook.DoneHook@v0.3.7  restart once accepted, Rodney <date>
RhHhCareerHook.HolidayHook@v0.3.7  restart once accepted, Rodney <date>
RhHhCareerHook.LeaveHook@v0.3.7  restart once accepted, Rodney <date>
RhHhSchoolLeaveHook.LeaveHook@v0.3.7  restart once accepted, Rodney <date>
RhHhManagerHook.JobHook@v0.3.7  restart once accepted, Rodney <date>
RhHhManagerHook.SchoolHook@v0.3.7  restart once accepted, Rodney <date>
RhHhCarMenuHook.AddHook@v0.3.7  restart once accepted, Rodney <date>
RhLiveQueryHook.GetObjectsHook@v0.3.7  restart once accepted, Rodney <date>
RhLiveLocHook.LocHook@v0.3.7  restart once accepted, Rodney <date>
RhqHelperHook.OfTypeHook@v0.3.7  restart once accepted, Rodney <date>
VnQueue.InsertHook@v0.3.7  restart once accepted, Rodney <date>
VnService.CreateHook@v0.3.7  restart once accepted, Rodney <date>
CbStoneHook.SpawnHook@v0.3.7  restart once accepted, Rodney <date>
LeaveJobDisposeHook.LeaveHook@v0.3.7  restart once accepted, Rodney <date>
EtdHook.PerformHook@v0.3.7  restart once accepted, Rodney <date>
FoLotHook.ReactHook@v0.3.7  restart once accepted, Rodney <date>
FoLotHook.DoorHook@v0.3.7  restart once accepted, Rodney <date>
SpawnFixHook.TrySpawnHook@v0.3.7  restart once accepted, Rodney <date>
QwAddHook.AddedHook@v0.3.7  restart once accepted, Rodney <date>
WildflowerTaskHook.GrowHook@v0.3.7  restart once accepted, Rodney <date>
SeasonImposterHook.RegenHook@v0.3.7  restart once accepted, Rodney <date>
RouteBackoffHook.BtStart@v0.3.7  restart once accepted, Rodney <date>
```

### Other changed methods: v0.3.6 lines with a technical reason (52), not rechecked against v0.3.7
```
CdHooks.CreateHook@v0.3.7  cannot sleep: Simulator.CreateObject has 0 sleep paths and 0 unresolved game calls in the call graph, scripts started by the native create cannot yield, CdSaw only fills lists and reads a stack trace. Limit: Steam 1.67 call graph; library and native calls assumed not to sleep (2026-12-25)
CdHooks.CloneHook@v0.3.7  cannot sleep: as CdHooks.CreateHook, with Objects.Clone. Limit: Steam 1.67 call graph; library and native calls assumed not to sleep (2026-12-25)
MtHooks.ResetOrig@v0.3.7  stub: body is a constant return (or empty) in v0.3.6 and now, only static -> instance form; the same 25 Patch calls install it, which overwrites its header with the target's (Fixes.Patch: SwapMethod + StubDirect), so the body never runs and a saved frame lands by the game's IL checksum (SavedStacks.SsTable stubs) (2026-12-25)
MtHooks.AddSupOrig@v0.3.7  stub: body is a constant return (or empty) in v0.3.6 and now, only static -> instance form; the same 25 Patch calls install it, which overwrites its header with the target's (Fixes.Patch: SwapMethod + StubDirect), so the body never runs and a saved frame lands by the game's IL checksum (SavedStacks.SsTable stubs) (2026-12-25)
MtHooks.TargetOrig@v0.3.7  stub: body is a constant return (or empty) in v0.3.6 and now, only static -> instance form; the same 25 Patch calls install it, which overwrites its header with the target's (Fixes.Patch: SwapMethod + StubDirect), so the body never runs and a saved frame lands by the game's IL checksum (SavedStacks.SsTable stubs) (2026-12-25)
MtHooks.GuidHook@v0.3.7  cannot sleep: tools/waiting-hook-sleep.ts class "no" for the released body (tag v0.3.6 build, all calls closed and sleep-free), so no save holds its frame. Limit: Steam 1.67 call graph; library and native calls assumed not to sleep (2026-12-25)
MtHooks.GuidOrig@v0.3.7  stub: body is a constant return (or empty) in v0.3.6 and now, only static -> instance form; the same 25 Patch calls install it, which overwrites its header with the target's (Fixes.Patch: SwapMethod + StubDirect), so the body never runs and a saved frame lands by the game's IL checksum (SavedStacks.SsTable stubs) (2026-12-25)
MtHooks.LotIdHook@v0.3.7  cannot sleep: tools/waiting-hook-sleep.ts class "no" for the released body (tag v0.3.6 build, all calls closed and sleep-free), so no save holds its frame. Limit: Steam 1.67 call graph; library and native calls assumed not to sleep (2026-12-25)
MtHooks.LotIdOrig@v0.3.7  stub: body is a constant return (or empty) in v0.3.6 and now, only static -> instance form; the same 25 Patch calls install it, which overwrites its header with the target's (Fixes.Patch: SwapMethod + StubDirect), so the body never runs and a saved frame lands by the game's IL checksum (SavedStacks.SsTable stubs) (2026-12-25)
MtHooks.CustomHook@v0.3.7  cannot sleep: tools/waiting-hook-sleep.ts class "no" for the released body (tag v0.3.6 build, all calls closed and sleep-free), so no save holds its frame. Limit: Steam 1.67 call graph; library and native calls assumed not to sleep (2026-12-25)
MtHooks.CustomOrig@v0.3.7  stub: body is a constant return (or empty) in v0.3.6 and now, only static -> instance form; the same 25 Patch calls install it, which overwrites its header with the target's (Fixes.Patch: SwapMethod + StubDirect), so the body never runs and a saved frame lands by the game's IL checksum (SavedStacks.SsTable stubs) (2026-12-25)
MtHooks.PosHook@v0.3.7  cannot sleep: tools/waiting-hook-sleep.ts class "no" for the released body (tag v0.3.6 build, all calls closed and sleep-free), so no save holds its frame. Limit: Steam 1.67 call graph; library and native calls assumed not to sleep (2026-12-25)
MtHooks.PosOrig@v0.3.7  stub: body is a constant return (or empty) in v0.3.6 and now, only static -> instance form; the same 25 Patch calls install it, which overwrites its header with the target's (Fixes.Patch: SwapMethod + StubDirect), so the body never runs and a saved frame lands by the game's IL checksum (SavedStacks.SsTable stubs) (2026-12-25)
MtHooks.FilterHook@v0.3.7  cannot sleep: tools/waiting-hook-sleep.ts class "no" for the released body (tag v0.3.6 build, all calls closed and sleep-free), so no save holds its frame. Limit: Steam 1.67 call graph; library and native calls assumed not to sleep (2026-12-25)
MtHooks.FilterOrig@v0.3.7  stub: body is a constant return (or empty) in v0.3.6 and now, only static -> instance form; the same 25 Patch calls install it, which overwrites its header with the target's (Fixes.Patch: SwapMethod + StubDirect), so the body never runs and a saved frame lands by the game's IL checksum (SavedStacks.SsTable stubs) (2026-12-25)
MtHooks.AlwaysOrig@v0.3.7  stub: body is a constant return (or empty) in v0.3.6 and now, only static -> instance form; the same 25 Patch calls install it, which overwrites its header with the target's (Fixes.Patch: SwapMethod + StubDirect), so the body never runs and a saved frame lands by the game's IL checksum (SavedStacks.SsTable stubs) (2026-12-25)
MtHooks.PlumbHook@v0.3.7  cannot sleep: tools/waiting-hook-sleep.ts class "no" for the released body (tag v0.3.6 build, all calls closed and sleep-free), so no save holds its frame. Limit: Steam 1.67 call graph; library and native calls assumed not to sleep (2026-12-25)
MtHooks.PlumbOrig@v0.3.7  stub: body is a constant return (or empty) in v0.3.6 and now, only static -> instance form; the same 25 Patch calls install it, which overwrites its header with the target's (Fixes.Patch: SwapMethod + StubDirect), so the body never runs and a saved frame lands by the game's IL checksum (SavedStacks.SsTable stubs) (2026-12-25)
MtHooks.OthersHook@v0.3.7  cannot sleep: tools/waiting-hook-sleep.ts class "no" for the released body (tag v0.3.6 build, all calls closed and sleep-free), so no save holds its frame. Limit: Steam 1.67 call graph; library and native calls assumed not to sleep (2026-12-25)
MtHooks.OthersOrig@v0.3.7  stub: body is a constant return (or empty) in v0.3.6 and now, only static -> instance form; the same 25 Patch calls install it, which overwrites its header with the target's (Fixes.Patch: SwapMethod + StubDirect), so the body never runs and a saved frame lands by the game's IL checksum (SavedStacks.SsTable stubs) (2026-12-25)
MtHooks.InsideHook@v0.3.7  cannot sleep: tools/waiting-hook-sleep.ts class "no" for the released body (tag v0.3.6 build, all calls closed and sleep-free), so no save holds its frame. Limit: Steam 1.67 call graph; library and native calls assumed not to sleep (2026-12-25)
MtHooks.InsideOrig@v0.3.7  stub: body is a constant return (or empty) in v0.3.6 and now, only static -> instance form; the same 25 Patch calls install it, which overwrites its header with the target's (Fixes.Patch: SwapMethod + StubDirect), so the body never runs and a saved frame lands by the game's IL checksum (SavedStacks.SsTable stubs) (2026-12-25)
MtHooks.AddrOrig@v0.3.7  stub: body is a constant return (or empty) in v0.3.6 and now, only static -> instance form; the same 25 Patch calls install it, which overwrites its header with the target's (Fixes.Patch: SwapMethod + StubDirect), so the body never runs and a saved frame lands by the game's IL checksum (SavedStacks.SsTable stubs) (2026-12-25)
MtHooks.IconOrig@v0.3.7  stub: body is a constant return (or empty) in v0.3.6 and now, only static -> instance form; the same 25 Patch calls install it, which overwrites its header with the target's (Fixes.Patch: SwapMethod + StubDirect), so the body never runs and a saved frame lands by the game's IL checksum (SavedStacks.SsTable stubs) (2026-12-25)
MtHooks.IconsOrig@v0.3.7  stub: body is a constant return (or empty) in v0.3.6 and now, only static -> instance form; the same 25 Patch calls install it, which overwrites its header with the target's (Fixes.Patch: SwapMethod + StubDirect), so the body never runs and a saved frame lands by the game's IL checksum (SavedStacks.SsTable stubs) (2026-12-25)
MtHooks.WinOrig@v0.3.7  stub: body is a constant return (or empty) in v0.3.6 and now, only static -> instance form; the same 25 Patch calls install it, which overwrites its header with the target's (Fixes.Patch: SwapMethod + StubDirect), so the body never runs and a saved frame lands by the game's IL checksum (SavedStacks.SsTable stubs) (2026-12-25)
MtShellHooks.LotIdHook@v0.3.7  cannot sleep: tools/waiting-hook-sleep.ts class "no" for the released body (tag v0.3.6 build, all calls closed and sleep-free), so no save holds its frame. Limit: Steam 1.67 call graph; library and native calls assumed not to sleep (2026-12-25)
MtShellHooks.LotIdOrig@v0.3.7  stub: body is a constant return (or empty) in v0.3.6 and now, only static -> instance form; the same 25 Patch calls install it, which overwrites its header with the target's (Fixes.Patch: SwapMethod + StubDirect), so the body never runs and a saved frame lands by the game's IL checksum (SavedStacks.SsTable stubs) (2026-12-25)
MtShellHooks.FilterHook@v0.3.7  cannot sleep: tools/waiting-hook-sleep.ts class "no" for the released body (tag v0.3.6 build, all calls closed and sleep-free), so no save holds its frame. Limit: Steam 1.67 call graph; library and native calls assumed not to sleep (2026-12-25)
MtShellHooks.FilterOrig@v0.3.7  stub: body is a constant return (or empty) in v0.3.6 and now, only static -> instance form; the same 25 Patch calls install it, which overwrites its header with the target's (Fixes.Patch: SwapMethod + StubDirect), so the body never runs and a saved frame lands by the game's IL checksum (SavedStacks.SsTable stubs) (2026-12-25)
MtShellHooks.NameOrig@v0.3.7  stub: body is a constant return (or empty) in v0.3.6 and now, only static -> instance form; the same 25 Patch calls install it, which overwrites its header with the target's (Fixes.Patch: SwapMethod + StubDirect), so the body never runs and a saved frame lands by the game's IL checksum (SavedStacks.SsTable stubs) (2026-12-25)
MtShellHooks.AddrOrig@v0.3.7  stub: body is a constant return (or empty) in v0.3.6 and now, only static -> instance form; the same 25 Patch calls install it, which overwrites its header with the target's (Fixes.Patch: SwapMethod + StubDirect), so the body never runs and a saved frame lands by the game's IL checksum (SavedStacks.SsTable stubs) (2026-12-25)
MtShellHooks.HoursOrig@v0.3.7  stub: body is a constant return (or empty) in v0.3.6 and now, only static -> instance form; the same 25 Patch calls install it, which overwrites its header with the target's (Fixes.Patch: SwapMethod + StubDirect), so the body never runs and a saved frame lands by the game's IL checksum (SavedStacks.SsTable stubs) (2026-12-25)
MtShellHooks.GlowHook@v0.3.7  cannot sleep: the original getter is sleep-free and the one unresolved call, PairedListDictionary.TryGetValue, is IndexOf plus an index read. Limit: Steam 1.67 call graph; library and native calls assumed not to sleep (2026-12-25)
MtShellHooks.GlowOrig@v0.3.7  stub: body is a constant return (or empty) in v0.3.6 and now, only static -> instance form; the same 25 Patch calls install it, which overwrites its header with the target's (Fixes.Patch: SwapMethod + StubDirect), so the body never runs and a saved frame lands by the game's IL checksum (SavedStacks.SsTable stubs) (2026-12-25)
MtShellHooks.PlumbHook@v0.3.7  cannot sleep: tools/waiting-hook-sleep.ts class "no" for the released body (tag v0.3.6 build, all calls closed and sleep-free), so no save holds its frame. Limit: Steam 1.67 call graph; library and native calls assumed not to sleep (2026-12-25)
MtShellHooks.PlumbOrig@v0.3.7  stub: body is a constant return (or empty) in v0.3.6 and now, only static -> instance form; the same 25 Patch calls install it, which overwrites its header with the target's (Fixes.Patch: SwapMethod + StubDirect), so the body never runs and a saved frame lands by the game's IL checksum (SavedStacks.SsTable stubs) (2026-12-25)
MtShellHooks.OthersHook@v0.3.7  cannot sleep: tools/waiting-hook-sleep.ts class "no" for the released body (tag v0.3.6 build, all calls closed and sleep-free), so no save holds its frame. Limit: Steam 1.67 call graph; library and native calls assumed not to sleep (2026-12-25)
MtShellHooks.OthersOrig@v0.3.7  stub: body is a constant return (or empty) in v0.3.6 and now, only static -> instance form; the same 25 Patch calls install it, which overwrites its header with the target's (Fixes.Patch: SwapMethod + StubDirect), so the body never runs and a saved frame lands by the game's IL checksum (SavedStacks.SsTable stubs) (2026-12-25)
MtShellHooks.InsideHook@v0.3.7  cannot sleep: tools/waiting-hook-sleep.ts class "no" for the released body (tag v0.3.6 build, all calls closed and sleep-free), so no save holds its frame. Limit: Steam 1.67 call graph; library and native calls assumed not to sleep (2026-12-25)
MtShellHooks.InsideOrig@v0.3.7  stub: body is a constant return (or empty) in v0.3.6 and now, only static -> instance form; the same 25 Patch calls install it, which overwrites its header with the target's (Fixes.Patch: SwapMethod + StubDirect), so the body never runs and a saved frame lands by the game's IL checksum (SavedStacks.SsTable stubs) (2026-12-25)
RhHhCarpoolHook.EndHook@v0.3.7  cannot sleep: the Career.CarpoolLotEndLocation getter and the park lookups have 0 sleep paths and 0 unresolved game calls. Limit: Steam 1.67 call graph; library and native calls assumed not to sleep (2026-12-25)
FtaHook.AdultTestHook@v0.3.7  lands by name: released and current IL checksum, signature, locals and stack types equal; the only callee change is FtaUnfit moved to FieldTripAdultCore.Unfit with the same body (2026-12-25)
FtaHook.BringHook@v0.3.7  lands by name: as FtaHook.AdultTestHook, FtaNoChaperone moved to FieldTripAdultCore.NoChaperone with the same body (2026-12-25)
FtaHook.CarpoolHook@v0.3.7  lands by name: as FtaHook.AdultTestHook, FtaCarpool moved to FieldTripAdultCore.Carpool with the same body (2026-12-25)
IpCowHook.CowHook@v0.3.7  cannot sleep: tools/waiting-hook-sleep.ts class "no" for the released body (tag v0.3.6 build, all calls closed and sleep-free), so no save holds its frame. Limit: Steam 1.67 call graph; library and native calls assumed not to sleep (2026-12-25)
LsfFruitHook.ExtendHook@v0.3.7  never on a saved stack: managed-callgraph query of AgingState::ExtendElderLifeSpan(float) = SAFE, closure 9 methods; its helpers LsfExtBefore / LsfExtAfter only read and write a field and count (2026-12-25)
MopFloorHook.MoppableHook@v0.3.7  cannot sleep: tools/waiting-hook-sleep.ts class "no" for the released body (tag v0.3.6 build, all calls closed and sleep-free), so no save holds its frame. Limit: Steam 1.67 call graph; library and native calls assumed not to sleep (2026-12-25)
SpkPlaceHook.PlaceHook@v0.3.7  frame may be in an older save, dropped once on the first load, left by Rodney 2026-12-24. the hook may sleep in EA's placement (the v0.3.6 comment at SpkBegin says so); a spawner's own task, not a Sim: that one spawn restarts or is lost on load [inferred]. Change: spawn gate (SgGate) and the clouded census note (CbSpawnPlaced)
UdDescHook.PosHook@v0.3.7  test limit: PosHook_v036 keeps the released body; its source differs only by the `UdReleasedCalls.` qualifier (unqualified would rebind InstHook_v035). Built DLLs (tag v0.3.6 and head): checksum 6f25fd2a, locals, stack and callee returns equal the released PosHook, unique (ssremap --tag v036); the helper forwards to Fixes.BeforeEnter, same body as released but for the bool return. Not covered: the Fixes.BeforeEnter frame itself (2026-12-25)
RouteBackoffHook.BtWho@v0.3.7  cannot sleep: tools/waiting-hook-sleep.ts class "no" for the released body (tag v0.3.6 build, all calls closed and sleep-free), so no save holds its frame. Limit: Steam 1.67 call graph; library and native calls assumed not to sleep (2026-12-25)
RouteBackoffHook.AsyncEligible@v0.3.7  cannot sleep: the only unresolved call is Predicate.Invoke in AsyncJigSyncCore.Holds, and JigPending passes sJigUnplaced only, which reads GameObject.InWorld (HasFlags being a bit test is inferred). Limit: Steam 1.67 call graph; library and native calls assumed not to sleep (2026-12-25)
```

## Not checked
No game run, no selftest-all, no gate. The technical reasons above against the v0.3.7 bodies.
