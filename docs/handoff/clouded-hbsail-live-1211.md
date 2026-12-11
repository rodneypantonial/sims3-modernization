# Handoff: clouded-hbsail-live-1211 (3, stopped at the context cap)

State: step 1 (data loss) is built, tested and registered; nothing live was run. Builds: ts3native.asi / ts3fixes.package / ts3fixes.package ...-on
(`clouded-hbsail-live-1211`). hbsail self-test: 25 of 25 core mutants killed plus glue needles; native: 10 of 10 killed, unmutated control green.
- [verified, code] -27 / -28: free codes; managed treats them as "lot untouched" like -21 (only -20 / -99 mean damaged).
- [verified, code] page references to the kept hull: `RcPageSet` took the whole vector, so the hull would have been saved by value in the dock's
  page. Fixed: a sail port passes the dropped ids only, so the hull is a token that resolves to the live object. Not seen live yet.
- swap-stack-audit: the Gangway.Dispose row was missing, added; green. `kCloudedHbSailLive` was missing from build-fixes.ts (tuning False), added.
- Twin hull / gangway hooks now act only with HsLiveOn (they ran with kCloudedHbSail, default ON, also for household boats).
- [verified, code] docked lane: no Dispose can delete a deck lot: the unit page-out zeroes the hull's deck lot id before the destroys, a kept port lot
  never reaches the unit op (RcUnitRefusal, sRcKeepWant), and the plain page-in (gate 0) makes no twin.
- The H0 native line now prints hull-x/z, imposter-x/z and dist ([layout inferred], dist=-1 when one of the two is missing).

Left: step 3 to 5 below (steps 1 and 2 are done except the household-boat needle / mutant). `regexCases` for the new H0 line.

## Step 1: what EA does, and the fix
- [verified, decompile] `Houseboat.Dispose` = `UnsetPortGangway` + `DetachAndDestroyHouseboatLot` = `lot.UnparentFromHouseboat` +
  `World.DeleteHouseboatLot(mHouseboatLotId)`. A page twin of the hull carries the same mHouseboatLotId, so its Dispose deletes the real
  deck lot. `Gangway.Dispose` = `GetHouseboat()?.OnPortGangwayDisposed()`: a twin gangway clears the live hull's port.
- [verified, code] gate 2 (`ClCreateBody`) makes a twin for every page record whose id is live, so the keep page-in did make both.
- [verified, disassembly] the lot writer 0xC6F520 calls the record writer 0x939220 at 0xC6F9B4; al=0 seeks back to before the id
  (0xC6F9C4) and does not count the record (the count is back-patched at 0xC6FA1D). The only other effect is that the writer returns al=0,
  which OutWrite only logs.
- Fix: native `g_clOmit` (RcKeep op 5 adds a kept id, op 6 counts, -1 = site not hooked); `ClWriteRecord` answers 0 for those ids
  while OutWrite writes that lot. OutWrite: -27 (hook or keep missing, lot untouched), -28 (left-out count differs from the ids on the
  lot, page deleted, lot untouched). Managed `HsRegisterOmit` (after RkRegister) refuses through `HbSailCore.PageOut`. So a page with
  a hull or gangway record is never accepted: no twin can exist, and all stays loaded on any doubt.
- Second layer: `HsTwinHull` (any live hull naming the same deck lot), `HsGangwayHook` (Gangway.Dispose cannot unpair another port).
- TreeDropDiag (default 0) hooks the same site: with it on, whichever patches first wins; the queue must leave it off.
- [inferred] a page reference to the hull from another object's script state resolves as before; stream seek-back inside a page package.
- Check: are -27 / -28 free OutWrite codes (grep `write -2` readers); does swap-stack-audit accept the Gangway.Dispose swap.

## Left, in order
1. Build native, then ts3fixes (low priority; tags as before: off `clouded-hbsail-live-1211`, variant `--on kCloudedHbSailLive`),
   register, `builds.ts check`.
2. Selftests (asserts already added in clouded-test.h and HbSailTest.cs): native, hbsail, cloudedhouseboats, recloud (WithoutIds); add
   glue needles to cloudedhouseboats/run.ts for HsRegisterOmit before OutBegin, `household-boat` (unknown household = owned=1, owned
   test `hb.Household == ah`) and its repro step regex in tools/harness/repros.json; mutants of PageOut / TwinHull / MayUnpair /
   H0Follows / ClOmitOk / ClOmits / household-boat; record with gate-check --record-mutation.
3. Repro `clouded-hbsail-live-h0`: steps of clouded-hbdock-live up to recloud-status `out [1-9]`; HbSailCheck "pairs"; "sail"; poll
   "h0" every 2 s until `follows=1` (max 600); "status" until running=0 arrived>=1; `recloud-in`; RecloudPending 0; "pairs" again
   `hulls=10 ok=10 bad=0` (10 = the world's count, confirm from the docked lane's run). Throwaway new-game world, never a player save,
   no save step. Extend HsH0Check so each h0 line also prints hull x,z and deck imposter x,z and their distance (today: renderer bits
   and metres moved only). logForbid `FAIL recount`, `before-objects .*-7`, `keep set lost`, `in-differ [1-9]`, `twin hull dispose`;
   logRequire `recloud omit lot=.* left-out=`, `page omit .* why=0`. recordGif.
   Queue clouded-hbsail-live-1211.json = copy of clouded-hbdock-live-1211.json (KeepObjects + RecloudKeep in its ini), new pins, without
   the `capture live` / `hbvis live` / `sail alarm kept` requires, require kCloudedHbSailLive, gateBranch, regexCases. Dry-run.
4. probe-out/queue/backlog/29-hb-sailing-live.sh.hold (copy of 27-hbdock-live.sh.hold); old 29-hb-sailing.sh.hold to backlog/dropped/.
5. Next agent: docs/394, PLAN, registry, pre-mortem, gate. The switch stays default OFF.
