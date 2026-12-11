# Handoff: clouded carry-save LAZY (2026-12-11, PARTIAL, third agent stopped at the context cap)

Branch `feature/clouded-carry-save-1211` (dev remote), worktree `.claude/worktrees/clouded-carry-save-1211`. Design: docs/1001
(§7 writer, §8 v2). RE: docs/51 §827. Reserved: doc 1001, §827, fixes 6285-6288. CL_IC_VERSION 14.

## Done (this agent)
- Step 1: native mutation rerun `--only carry` 6/6 killed, recorded (gate-check); managed CloudedCarryCore 14/14 killed, recorded.
- Step 2 code (compiles; `selftest.exe --clouded` PASS; ts3native.cpp /W4 /WX compile ok; managed `build-fixes.ts` ok):
  - native clouded-carry.inl: `ClCarryUnpack` (ClCarryRes split), `ClCarryIds` (held ids from the record itself: managed knows no
    id for a proxy-less held object), `ClCarryKeys` local flags from the m-list (I-827-4, new inference), `ClCarryFileRes` (reads
    only header + index + the resource from saveload-source.nhd), `ClCarryPrepare` (op 0: record, ids, table, keys BEFORE the
    pick), ops 6 (bind MonoMethod*, name checked at +0x10), 7 (old index / group / int.MinValue end), 8 (new index; 0x7FFFFFFF =
    group), 9 (record KB), `ClCarryWrite` thunk (emit via mono_runtime_invoke 0xEA1090 -> patch -> key replay -> 0x7D8290 /
    0x4DDAB0 / 0x7D7840), failure after the pick = EA's write + `ctx+0x14 = 0` (save marked failed, I-827-5: EA aborts on it,
    inferred), `ClCarryInstall` (B8 imm32 over `8B 06 8B 40 28`, 12-byte check) wired in clouded.cpp init.
  - managed CloudedCarry.cs: `CarryBind` (reflection on LoadSaveManager.mObjectGroupWriter / sInstance / ObjectGroupSaving,
    ScriptObjectGroup.PreSave, CarryEmit MethodHandle -> op 6), `CarryMapOk` (CloudedCarryCore.MapOk, before the pick),
    `CarryEmit` (group: AddGroup, event, PreSave, AddObject; then each held object AddObject; op 8).
  - tests: TestClCarryWriter (ids, plan, ops 7/8, method name, ready gate), key local flags; cloudedcarry MapOk + 5 mutants.

## Left, in order
1. Rerun native mutation (`node tools/mutate-clouding-native.ts --tree <wt> --n 8 --only carry`, BelowNormal) on the new inl and
   record it; managed already recorded for this CloudedCarryCore version.
2. Static review of ClCarryWrite vs docs/51 §827 (ret 0xC via __fastcall 5-arg; 0x7D6E40 key order {instLo, instHi, type,
   group}; 0x4DDAB0 return in al). Add ledger entries I-827-4 (m-list = local handles) and I-827-5 (ctx+0x14 = 0 aborts the save)
   to docs/51 §827 and doc 1001 §5 pre-mortem (+ held group ObjectGroupSaving event fired by reflection; 0xB125533A from the live
   lot before the call, V-827-1, round-trip diff must cover it).
3. Counter 6288 (op 9 KB) not wired in CarryPick yet. Ready check is live now (op 0 real) but only when the thunk installed and the
   emitter bound: say so in doc 1001 §6/§7 and PLAN.
4. v2 probe (prompt step 4): dry `PersistReader` read of a cached blob into a detached object then AddObject; answer in §8.
5. Merge reserve-ids lane and SaveRefuse parts if their gate-check passed; else note.
6. Builds (4) + builds.json `asi|ini|fixes|agent.clouded-carry-save-1211`; queues (a)-(d) with gateBranch, regexCases, dry-run;
   no chain.
7. Docs 1001/51/index, PLAN, fix-ledger; `selftest-all --changed` (not run by this agent), gate-check.
