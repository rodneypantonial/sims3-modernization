# oldframes: release bases (2026-12-28), unfinished

Done (5bfa0db92): buildRef builds releases that predate TS3_REF_DIR / TS3_BUILD_DIR; SsRemapCore refused comment corrected.
Scratch scans (not committed): C:\ts3wt\.rv-tmp\oldframes-bases-1228-{scan,q4}.ts (run from the worktree's tools/), log -scan2.log.
[verified] below = read or counted from these scans and the decompiled s167 ScriptCore.

Open:
1. BASES still v0.3.5-v0.3.7; Refused unchanged. scan2 compared v0.2.5-v0.3.7 (tags; no -contrib pre-releases, which have no local tag).
   v0.1.x and v0.2.0-v0.2.4 not compared (the TS3_BUILD_DIR fix landed after the scan started; rerun).
   Other-method landings to triage (ROWS in the log): VehicleLegHook.PerformActionHook to BoatLegHook, ReceiveHook.RecvHook to RecvFixes,
   ParkingSpotHook.SpotHook to SpotInner, DoorGenHouseholdHook.AddHook to RemoveHook, BuRouteHook.RouteEnded, VnInst.RunHook, Fixes.SwFinish.
2. Stub comparison: many released sums equal a game method sum (1.67 and 1.69, STUB section). Only hooked targets are stubs at run time;
   that filter is not done. Refused only guards AddOwn: a stub hit cannot be refused without also changing Find (which would drop EA's own stubbed frames).
3. SKIP output: run.ts already says "SKIP, ...; no released frame was compared". No change made. The game-method comparison is not in run.ts.
4. The save writes a lambda as `<Method>`; Read matches by StartsWith and returns null on two matches [verified, decompiled].
   Fixes+<>c__DisplayClass* holds <FcTick>b__433 (0x4add9a7c, refused) and b__434: b__433 would drop on every reload if saved.
   FcTick runs from CbStep (plain CbTask, not saved) and agent commands [inferred], so no change. SrTestHold has one lambda: no.
   Wider: about 214 sleep-capable lambdas share a saved name; those whose sum is not unique among ours and stubs also drop (not analysed).
