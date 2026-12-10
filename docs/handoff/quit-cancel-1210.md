# Handoff: bugfix/quit-cancel-stone-pair-1210 (WIP, context cap)

Base 9c37a9972 (merge/clouded-cost-1208v). Dev PR #3 comments 7579265280 (EA quit crash) and 7578800400 (China WeatherStone).
NOT built, NOT selftested yet. Next agent: finish, build, selftest, docs, queue, commit, push.

## Done (uncommitted parts now in this WIP commit)
- `native/ts3native/eafix.cpp` VbFreeDelay ring (docs/67 §44.2, new section to write): entries tagged (bit 0 = pinned wrapper);
  `VqStillOurs` (wrapper pin within 0x3F000000..0x40000000, owner +0x70 == 0, SEH-guarded read) before every free (drain and
  ring-full early free) -> stale left, not freed; `VqPush` refuses a second push of a queued block (dups); world quit no longer
  frees: `g_vqHold` (VqPush drains nothing) until the next "world load" flush. Counters appended: stale, dups, held (block has no
  registry row, no readers).
- `native/ts3native/eafix-test.h`: ring-full test on real memory; new block for stale/dup/quit-hold/world-load release.

## To do
1. Native sliced page-in cancel at quit: `clouded.cpp` ClQuitImpl calls `ClSlFlush("quit")` (runs EA's lot load to the end +
   post = object creation during teardown). Replace with `ClSlCancel("quit")` in `clouded-sliced-ops.inl` (forward decl beside
   ClSlFlush's in `clouded-sliced.inl` line ~271): refuse inside a slice / off main fiber (log); else `ClSlVtRemove()`,
   `ClSlLeaveSlice()` (no-op if not held), `L.ls.locked = false` (CS fully left between slices; re-entering would leave EA's
   inner counts held), `ClSlEnd(true)` (fiber abandoned, never resumed or freed, as the fault path), `ClLayerTeardown(L.ls)` in
   __try, `g_clSlHidN = 0` (no unhide calls), `g_clInPageIn = 0`, `L.on = L.held = L.rcReady = false`, do NOT set g_clSlBad.
   Log `sliced-pagein: cancelled lot=0x%016I64X why=%s slices=%lu (fiber abandoned: no post, no creates)`. Host test: split the
   fiber part (abandon) into clouded-sliced.inl and test it in clouded-sliced-test.h (start TslBody, one slice at budget 100,
   abandon, next ClSlStart gets a new fiber and runs whole).
2. Managed `mods/ts3fixes/src/CloudedSliced.cs` SpiModeGate: when `GameStates.IsWorldShuttingDown || IsGameShuttingDown`
   (LeaveInWorld = main menu, InWorldToQuit = exit, ReloadWorld = load another save, ToMainMenu) drop managed records without
   SpiSliceRest/SpiActivate (no native, no flag calls), log a cancel line (pure `CloudedSlicedCore.QuitCancels` + line helper,
   selftest), native cancels at `CloudedIc.Quit()` in CbWorldQuit. Travel: the travel save flush (CbSaveHook "travel") is in the
   live world before teardown: keep; CbStep already returns early while travelling/shutting down (no new starts).
   Not changed (risk to note): `RcWorldQuit` -> `RcSliceFlushAny("quit")` finishes a sliced re-cloud drop at quit.
3. China stone: no EA logs locally (probe-out grep: none). The comment's line 5718 text "spawn lot=... class WeatherStone left 1"
   is CbForceSpawn's harness line (CloudedBorn.cs ~2245, fills sCbHarnessStones), placed AFTER the recloud out (5589), so the
   recloud census (CloudedRecloud.cs RcFinish ~1597, `Grown(was, now, keptIds)` with r.Kept from page-out time) counts the
   harness stone + its 2 parts as grew +3 [inferred]. Decision (main): pair, do not exclude. Implement in RecloudCore:
   `HarnessMade(line, tags, parentOf)` (StoneMade with reason "Harness.*", tags = sCbHarnessStones keys) and
   `SpawnerMade(line, IDictionary<ulong,ulong> madeBy, parentOf, Predicate<ulong> spawnerLive)` (reason "ObjectSpawner.*", only
   while its spawner is live); fill madeBy in CloudedReplay.cs CbVacationPreSpawn by diffing each spawner's `mObjectSet`
   (Dictionary<IGameObject, SpawnedObjectData>) keys before/after its attempts; clear with sWsTags (CloudedRecloud.cs line ~127).
   Two more LiveMadeJoined calls in RcFinish; extend the stone-made DiagLine to "=Harness." / "=ObjectSpawner.". Untagged
   duplicates stay growth (FAIL). Tests: tools/selftest/recloud/RecloudRandomTest.cs next to the §194/§196 blocks; regex in
   tools/harness/clouded-objdiff.ts (like STONEPAIRED) with match/noMatch asserts.
4. Build (`native/ts3native/build.cmd <out>`, managed build script), register builds.json `<kind>.quit-cancel-1210` + sha256.
5. Queue (dry-run only, do not start): SV quit during a sliced page-in (SlicedPageIn=1, VbFreeDelayMs>0, main_menu step while a
   page-in is in flight; mustMatch `sliced-pagein: cancelled` and `held until the next world load`, scriptErrorsMax 0,
   household-untouched) + China round trip (roundtrip `differs 0`, stone-made `=Harness.spawn`). regexCases for each.
6. Docs: docs/67 §44.2, docs/384 (quit cancel), docs/370 (stone pairing §), docs/51 inferred entries, index line, ledger via
   tools/agent-merge.cjs, PLAN.md. `node tools/selftest-all.ts --changed --base 9c37a9972`, then one full locked run.
7. Commit (last lines `Assisted with AI` + Claude-Session line from the brief), push to dev.

Game job was running at start (sv-careers-settle-whole, chain-clouded-worlds-1208v): do not run the game.
