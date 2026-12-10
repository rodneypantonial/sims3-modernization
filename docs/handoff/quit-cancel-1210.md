# Handoff: bugfix/quit-cancel-stone-pair-1210 (WIP 2, context cap)

Base 9c37a9972. Dev PR #3 comments 7579265280 (EA quit crash), 7578800400 (China WeatherStone). Main's decisions (12-10):
cancel (not flush) sliced page-in and sliced re-cloud drop at quit; no fiber leak; stone pairing by id; post nothing on PR #3.

## Done (this commit; built + selftests green locally)
- VbFreeDelay ring (docs/67 §44.2): stale/dup checks, held from world quit to world load (WIP 1).
- Native `ClSlCancel("quit")` (clouded-sliced-ops.inl) replaces `ClSlFlush("quit")` in ClQuitImpl; log
  `sliced-pagein: cancelled lot=... why=quit slices=N (fiber dropped: no post, no creates; freed N)`.
- No fiber leak: `ClSlCore.dropped[4]`; ClSlEnd(true) parks the fiber; `ClSlDropFree` DeleteFiber's it when EA's mark state
  [0x11F3078] == 0 (no collection in progress, incremental Boehm), never the fiber in flight; called at cancel, ClSlStart,
  ClSlBeginImpl. Counter v235 `spFiberFreed` +0x6D10 (registry native-v235 reserved), size 6981 int32, all asserts updated.
  Selftest (clouded-sliced-test.h): kept while marking, freed after, cancel mid-body -> next start new fiber runs whole.
  `build.cmd out-qc1210`: selftest ok.
- Managed: `CloudedSlicedCore.QuitCancels` + `QuitCancelLine`; SpiModeGate drops records (SpiReset) when the world/game shuts
  down. `RcSliceQuitCancel` replaces `RcSliceFlushAny("quit")` (line `recloud: quit-cancel lot=... at= ticks= (no flush at quit)`).
  Static check: every save flushes first (RecloudSavePageIn `RcSliceFlushAny("save")`, CbSaveHook SpiFlushAll, native ClSavePre);
  no quit path writes a save after the cancel [inferred from the hook order; save-and-quit saves before quit].
- Stone pairing: `RecloudCore.HarnessMade` (sCbHarnessStones, tagged at spawn already, CloudedBorn ~2244) and `SpawnerMade`
  (sSpMadeBy filled in CbVacationPreSpawn by mObjectSet diff, cleared with sWsTags, spawner must be live); RcFinish calls both;
  stone-made DiagLine includes =Harness./=ObjectSpawner.
- Tests: cloudedsliced run.ts (QuitCancel regex), recloud run.ts (§197 wiring + §202 checks), clouded-objdiff.ts STONEMADE and
  QUITCANCEL regexes with match/noMatch. ts3fixes built (build-fixes.ts ok). game-copy junction created in this worktree
  (remove link only before worktree removal).

## To do
1. Register builds (`node tools/builds.ts`, see its usage): ts3native.asi.quit-cancel-1210 (native/ts3native/out-qc1210),
   ts3fixes.package.quit-cancel-1210 (build/ts3fixes.package); bump TS3NATIVE_VERSION (ts3native.cpp line 21) first, rebuild.
2. `node tools/selftest-all.ts --changed --base 9c37a9972`, then one full locked run.
3. Queue (dry-run only): SV quit during a sliced page-in (SlicedPageIn=1, VbFreeDelayMs>0), quit during a re-cloud drop, China
   round trip if available; regexes = clouded-objdiff.ts QUITCANCEL / STONEMADE (regexCases).
4. Docs: docs/384 §16 (quit cancel + fiber free), docs/370 §197 (recloud quit cancel) + §202 (pairing), docs/67 §44.2, docs/51
   §790 (reserved: mark-state-0 => empty mark stack [inferred]; save-before-quit order [inferred]), index line, registry.md
   v235 row, ledger via tools/agent-merge.cjs, PLAN.md.
5. Commit + push dev (token helper, memory dev-push-personal-token).
Game job was running (chain-clouded-worlds-1208v): do not run the game.
