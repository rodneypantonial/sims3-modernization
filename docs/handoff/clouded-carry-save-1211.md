# Handoff: clouded carry-save LAZY (2026-12-11, WIP, stopped at the context cap)

Branch `feature/clouded-carry-save-1211` (dev remote), worktree `.claude/worktrees/clouded-carry-save-1211`. Off dev 92fdc5a17 with
`feature/clouded-deferred-catchup-1211` @35fc5683e merged in. Design: docs/1001. Reserved: doc 1001, docs/51 §827, fixes 6285-6288.

## Done
- native clouded-carry.inl: `ClCarryPatch` (all-or-nothing), defer row 8th column t0, DeferRow what 2/3, DeferStage op 5
  (`ClCarryStage`), `Carry` icall (ops 0 ready, 1 stacks, 2 mark, 3 clear), `[Clouded] CarrySave` read (ini 1), CL_IC_VERSION 14,
  stub row. `TestClCarry` passed before the icall/stub edit; the last edit (Carry stub row) is NOT rebuilt: run the native selftest first.
- managed: CloudedCarryCore.cs (pure), CloudedCarry.cs (pick in CslPageInDeferred, stage, refuse check in SbNotSettled, reset),
  per-lot T0 in CloudedSaveLoad.cs (`CslLotT0`, CslAl.T0, CslAlarmBackIf per alarm), kCloudedCarrySave + `cloudedcarrysave`.
  NOT compiled yet.
- Behaviour now: `ClCarryTabReady` returns 0 (shortcut), so every F lot still pages in at a save: inert until the writer lands.

## RE answers (ts3-static-re 2026-12-11, Steam 1.67; write into docs/51 §827 and docs/1001 §7)
- Site: 0xAB4A06 `8B 06 8B 40 28 51 52 57 8B CE FF D0` (lot slot +0x28 call in 0xAB49C0; only caller 0xACBAA0 in 0xACB8A0). Patch 5
  bytes with `B8 <thunk>` (mov eax), thunk thiscall `ret 0xC`; args: stream context, resource-key table (0x7D69B0), script I/O set.
  Return ignored; success via ctx+0x14. Before it 0xC6DA40 writes resource 0xB125533A/0x00C0A9F3 from live lot+0x2D0.
- 0xC6F520 layout (key type 0x4D1A5589, group 0, instance lot id; opened 0x7D8290(&key,1)): u32 0x14, two key tables (0x93BFC0),
  transform (+0x64), float (+0x68), u32 A, u32 B (embedded script stream offset/size; 0/0 in a game save), i32 group index (= A+8),
  u32 object-section size, u32 count (both back-patched), per object u64 id + 0x939220 record (components u32 type + u32 size; script
  index 8 bytes before the end of the script component data), shared sections (0x937450). No checksum/clock/guid/pointer.
- Load-side reads: script index `call 0x565700` at 0x950343 (stack index next, 0x950367), group index `call 0x4DD700` at 0xC70C51;
  tell 0x7D8240. F lots are never read by EA before the save, so the patch table must come from a forward parse of the cached record
  (component walk: check whether 0x939220 writes a component count) or a dry read.
- Blockers: arg2 key table is written after the thunk (0xACBABD, group 0xF0B54D): refill from the .nhd copy (0x7D71C0).

## Left
1. Rebuild native selftest + build.cmd; compile ts3fixes; fix errors.
2. Native writer thunk + table builder (forward parse) + key-table refill; managed re-emit (`PersistWriter.AddObject` per held object,
   via `ObjectGroupSaving` or a native-called hook) feeding old->new pairs; per-lot size log (counter 6288).
3. tools/selftest/cloudedcarry/run.ts (CloudedCarryCore + mutants: Why order, Refuse >=, LotT0 clamp, RowT0) and register in selftest-all;
   `mutate-clouding-native.ts --only carry` (add clouded-carry.inl to its file list) and `gate-check --record-mutation`.
4. Queues (dry-run, no chain): (a) save/load census equal, (b) save-time ABBA carry on/off (abba.ts), (c) mod-off load of a carried
   save, (d) save, wait 3 sim days, page in, catch-up steps = 3.
5. docs/51 §827, docs/index.md line for 1001, PLAN.md, fix-ledger, builds.json (4 builds, BelowNormal), selftest-all --changed, gate-check.
6. Merge `bugfix/clouded-saveload-reserve-ids-1211` when it lands (ids reserved for carried lots: they stay F, so its fill covers them).
