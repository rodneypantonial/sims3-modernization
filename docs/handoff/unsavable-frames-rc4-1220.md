# Unsavable hook frames, fix B for rc4 (handoff, 2026-12-20)

Branch `bugfix/unsavable-frames-rc4-1220` from merge/v036rc4-1219 @d928468ec0. Design and save rule: docs/handoff/unsavable-hook-frames-1220.md (branch bugfix/unsavable-hook-frames-1220 @e580c20410). Nothing built, no selftest, no queue, no gate yet.

## Done (uncompiled, WIP)
- SeatClash.cs: ScChairHook/ScStoolHook.RouteHook keep `bool began` (ScBegin/ScEnd look the run up in sScRuns again; ScEnter/ScExit/ScPushed unchanged). ScPushHook.PushHook has no ScRun local (`seated` flag, ScPushedAt looks the run up); the v0.3.5 body is kept as `PushHook_v035` (its run==null frame is the common healthy one). ScTakenEarly: the lookup moved to ScOtherOn (enumerator and ScRun locals leave the waiting frame).

## Still to do, in this order
1. NextPlan.cs `NpPass` (line ~139): split the part before `a.TryFindBestAction()` into a helper that holds `NpGap g` and returns `ms0`, `eaNow` (out params, primitives); NpPass keeps only primitives, EA types (q, a, h). Check NpEaNow/NpOn do not sleep. No `_v035` needed (g was always set at the sleep, so no healthy old frame exists).
2. TendSkip.cs `TcRoute` + ClipEngine.cs: replace the `Predicate<GameObject>` lambda (closure class on the frame from method entry, and CcPlan sleeps in CcGrace) by a `GameObject target` parameter and a static `CcIsTarget(o, target)` = `o == target || o is Soil || o is Plant && BuFlat(o.Position, target.Position) < 0.05f`; CcIgnorable/CcNextBlocker/CcNearDoors take `target`. CcPlan has one caller (TcRoute). Also check `RoutePlanResult` / `Vector3` locals are EA types (assumed fine).
3. StairDup82.cs `SwePortalHook.StartHook`: move the `AddAlarm` + lambda into `static AlarmHandle SweArmDeadline(Sim s)`; StartHook then has no closure (the lambda captures param `s`, so the display class sits on the frame from entry). StartHook_v035 already exists.
4. VenuePickTime.cs `VenuePickHook.PickHook`: local `VpPick p` (our class) is held across PickOrig; keep a bool and find the open pick again by task (VpOpen). BuRouteHook (BlockedUse.cs:396) and LdsQueueHook.WaitHook (ShareLanes.cs:367): locals are EA types and primitives as read; the offline scan still lists 6 and 2 saves, so find the cause (arguments / `ref timeoutInMinutes` / try-finally state) before changing.
5. Static check (cheap form): per method of a patch-table hook class and its callees that can reach an `*Orig`, list locals/arguments of a type declared in Ts3Fixes (class, struct, enum, `<` compiler class) -> allow.txt with a reason. Fixture + selftest-all entry. tools/managed-callgraph.ts (`--mods`) parses IL; export its local-signature parse. Note the existing `savestackmap` (docs/1016 section 9, off by default) writes the stack the unmodded game would: an alternative that covers every hook at once.
6. Build Steam + EA packages like rc4b (reserve version/slot via tools/registry.ts, builds.json `<kind>.unsavable-frames-rc4-1220`, pins, read-back); `node tools/mod-method-diff.ts` vs v036rc4b must list only these methods; run hookbodies, `ssremap --tag v035`.
7. Queues: copy bugfix/srm3-rc4arm-1220 @6e22b03021 queue with the new package, saves under new names; short seat case (dining chair, bar stool) for new package and rc4b via `presave_dump` agent op (bugfix/srm3-savefail-1220 @81d0f428fa); smoke with the v0.3.6 rules. `gateBranch` set.
8. `node tools/selftest-all.ts`, commit, push dev, `node <main>/tools/harness/gate-check.ts --branch bugfix/unsavable-frames-rc4-1220`, dry runs, arm only as: `TS3_PROPAGATE=0 node tools/harness/chain.ts ... srm3-fixarm-1220 --after v036rc4-saveident-1220` from this worktree; prove no cycle.

## Pre-mortem
- A new body that csc compiles with a hidden temporary local of a persistable-unsafe type: check the IL.
- Load of an rc4 save with a frame in a changed body resets that Sim once (only bodies with a healthy old frame are kept: PushHook).
- Run record cleared by the 256 cap: ScEnd then only drops the hold on failure.
