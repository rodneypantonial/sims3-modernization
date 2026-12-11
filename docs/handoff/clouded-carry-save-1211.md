# Handoff: clouded carry-save LAZY (2026-12-11, PARTIAL, second agent stopped near the context cap)

Branch `feature/clouded-carry-save-1211` (dev remote), worktree `.claude/worktrees/clouded-carry-save-1211` (game-copy junction
created). Design: docs/1001 (§7 writer status, §8 v2). RE: docs/51 §827 (V-827-1..8, I-827-1..3). Reserved: doc 1001, §827,
fixes 6285-6288. CL_IC_VERSION 14: no collision on the 1210/1211 dev branches (highest other = 13), not registry-tracked.

## Done
- Managed compiles (`node tools/setup/build-fixes.ts`); `kCloudedCarrySave` in TUNING_XML; `CloudedIc.Carry` wrapper.
- Native builds, selftest ok (`build.cmd out-cc`). Pure writer pieces in clouded-carry.inl (`static inline` until the thunk uses
  them): `ClCarryRes`, `ClCarryBuild`, `ClCarryKeys`, `ClCarryPatch`; `ClDbpf` gained an optional location out. Tests:
  `TestClCarryBuild` in clouded-carry-test.h.
- tools/selftest/cloudedcarry (9/9 mutants killed); `mutate-clouding-native.ts` now includes clouded-carry.inl (`--only carry`).
  Native mutation run 1: 4/6 killed (survivors: `newGroup < 0` off-by-one, Carry icall gate or-and); tests added for both in
  TestClCarry (icall gate, group 0), rerun with `--n 8` was in flight at handoff: rerun it, record with gate-check.
- v2 verdict (docs/1001 §8, V-827-8): raw blob appends NOT valid (OBJS records hold per-save object/class/key indexes); needs a
  re-serializer, ~2-3 agent days + 4-6 live jobs + 1-2 nights; cheaper option to check first: dry PersistReader load + AddObject.
- Docs 1001 / 51 / index / PLAN / fix-ledger.

## Left, in order
1. Thunk at 0xAB4A06 (docs/1001 §7 item 1, V-827-6): `B8 <thunk>` over `8B 06 8B 40 28` (5 bytes; `call eax` stays), byte-check
   the site first; thiscall ecx = lot (id at lot+0x48/+0x4C as `ClDeferSkip` reads), args ctx, keytab, ioset, `ret 0xC`.
   Not carried: tail-jump to `[[ecx]+0x28]`. Carried: `ClCarryRes` (type 0x4D1A5589 and 0x05ED1226 from saveload-source.nhd),
   `ClCarryBuild` (ids = held object ids of the lot, ascending), managed map (item 2), `ClCarryPatch`, write, key replay
   (`0x7D6E40` in handle order), close. Any refusal after the pick: call the original (EA writes the empty live lot!) - so the
   table and map must be built and checked BEFORE the barrier picks carry (op 0 ready), not in the thunk.
2. Managed re-emit (V-827-7): the writer session exists only inside the save; the thunk must call ts3fixes (mono invoke like
   taskseam.cpp) -> `PersistWriter.AddObject(held object)` per held object (reflection on ScriptCore `LoadSaveManager` writer) and
   `SaveObjectGroup` for the group; old index = `sCslHeld` key (held save index). Check statically that AddObject on a held
   (proxy-less) object writes the object (not only an index).
3. `ClCarryTabReady` = res + build ok for the lot (op 4 to push held object ids from managed before op 0); `ClCarryStacks` =
   any stack index != -1 in the table.
4. Mutation: run `node tools/mutate-clouding-native.ts --tree <worktree> --n 6 --only carry`, then `gate-check --record-mutation`
   (managed: cloudedcarry 9 killed, 0 survived).
5. Builds (4, BelowNormal), register `asi|ini|fixes|agent.clouded-carry-save-1211` in builds.json; queues (a) save/load census +
   table census (refusal codes per lot), (b) save-time ABBA carry on/off, (c) mod-off load of a carried save, (d) save, wait 3 sim
   days, page in, catch-up steps = 3; each `gateBranch`, regexCases, dry-run; no chain.
6. Merge `bugfix/clouded-saveload-reserve-ids-1211` (gate PASS) and SaveRefuse from `feature/far-sim-takeover-1211` when done;
   until then the refusal falls back to page-in.
7. `selftest-all --changed`, gate-check.
