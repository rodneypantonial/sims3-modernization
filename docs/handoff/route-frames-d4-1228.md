# route-frames group D4 (branch bugfix/route-frames-d4-1228, base 73326d37b)

Goal: no class, struct, closure or delegate of ours in a frame during a route plan. Plans stay asynchronous (not open60.md "fix A").
Fix forms per method: route1228 scratch notes open60.md and open60-c.md.

Fixed. Tests: builds 1.67 and EA 1.69, waitinglocals, saveaudit, householdexempt, woohoosnap, socialjigclip, bunkmakebed, sinkfree, stairnear PASS; hookbodies FAIL only on RouteBackoffHook rows (from the base branch). Not run: strict list against the old bodies.

Fixed:
- WhsBegin: token overload plus WhsNear; frozen callers keep the 3-argument wrapper.
- SjcBegin2: both plans; case read again in SjcIgnore / SjcMoreJig / SjcPlanned.
- SnfTryJoin: SnfJoined / SnfAdd helpers.
- SnrAfterPlan: SnrNearRoute helper.
- BkRoute: already fixed before this lane (live BkRouteHook.RouteHook and BkRouteT hold a token; BkRoute(BkCase) runs only from the frozen RouteHook_v035). Strict entries added as a guard.

Left, not started:
- FcpPickTile (FireClip.cs:149): local FireReachPolicy and the sort closure held across FrPlan. Sort in a helper; per tile SaveHold.Put, pass the number, Drop in finally. Needs FrPlan(actor, long hp, ...), which belongs to the FrPlan fix (FireReach.cs:33, callers :155, :169, :174; check that the lane doing FrPlan has not changed it already). Add '::FcpPickTile' to STRICT.
- PeBreakHook.RunHook (PrivateEyeCase.cs:276): move the whole `if` block before `return RunOrig();` into a static helper taking `object ia` (lock key is `this`). Add 'PeBreakHook::RunHook' to STRICT; then drop its two waiting-hooks.txt "no-sleep" allow lines for RunHook (an unused line fails).
- DsRepair closure (DesimSave.cs:966): find which task runs it. waiting-hooks.txt lines 152-153 say save path or CbTask.Simulate (plain tasks, never written), proof under SAVE ROOTS; if that holds, no fix needed. Not verified by this lane.
- hookbodies allow.txt lines, reason "one transient restart at load, accepted by Rodney for all older releases", for whatever hookbodies reports.
- Callers one level up: checked only JigStart/JigBegin (clean) and UseStart (still has its BuCase local `k` across no sleep of ours; BuBegin belongs to another lane). Not checked for SnfTryJoin, SnrAfterPlan, WhsBegin beyond UseStart.
