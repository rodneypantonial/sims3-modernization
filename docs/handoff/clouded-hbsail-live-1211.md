# Handoff: clouded-hbsail-live-1211 (stopped at the context cap; ts3fixes compiles, nothing run, native not built)

Done: code for steps 1 and 2. `kCloudedHbSailLive` (default OFF) in CloudedHbSailLive.cs: the unit re-cloud keeps hull, gangway and
what is slotted under them live (RcOutIter "sail" keep set), no visual op 11, no departure note. Page-in: RcBeforePageIn sends the kept
count again (RcKeep op 4; native now allows it on a CL_KEEPS page row, `ClRckRecount`), RcFinish leaves kept / visiting boat objects out
of the census, pose and refs, HsFinish puts the hull's port back, HsTwinHull stops a page twin's Dispose from deleting the deck lot.
A boat that sailed pages in when the camera or the household is at its new port (HsLiveStep). Switch off = today's page-in before departure.
Saves: HsBeforeSave snaps first (Rodney 12-11), then the save pages the unit in (unchanged).
Harness: reflect_call HbSailCheck "h0" -> `hbsail: h0 hull=0x.. docked=0 moved=N bits=N deckout=1 follows=1`
(follows = HbSailCore.H0Follows: bits 1+4+8+16+32 and moved >= 20 m).

Left, in order (read only CloudedHbSailLive.cs and this):
1. Build native (native/ts3native/build.cmd). ts3fixes: `build-fixes.ts --tag clouded-hbsail-live-1211` (off) and
   `--on kCloudedHbSailLive` (variant for the queue; this one was compiled OK). Register all, `builds.ts check`.
2. Repro `clouded-hbsail-live-h0`: steps of clouded-hbdock-live up to recloud-status `out [1-9]`, then HbSailCheck "sail", then poll
   HbSailCheck "h0" until `follows=1` (every 2 s, max 600), then "status" until running=0 arrived>=1, then `recloud-in` + RecloudPending
   0 + pairing bad=0. logForbid `FAIL recount`, `before-objects .*-7`, `keep set lost`, `in-differ [1-9]`. recordGif.
   Queue clouded-hbsail-live-1211.json = copy of clouded-hbdock-live-1211.json (ini already has KeepObjects + RecloudKeep), new pins,
   drop the `visual capture live` / `hbvis live` / `sail alarm kept` requires, require kCloudedHbSailLive, gateBranch. Dry-run.
3. Backlog script 29-hb-sailing-live.sh.hold (copy of 27-hbdock-live.sh.hold: names, SET, its native from this branch); move the old
   29-hb-sailing.sh.hold to backlog/dropped/.
4. Selftests + mutants: hbsail (H0Follows), recloud (WithoutIds), native ClRckRecount; record with gate-check --record-mutation.
5. Pre-mortem, docs/394 and PLAN.md entries, registry.

Not verified [inferred]: the deck imposter riding a live hull (H0); the twin hull / gangway of a keep page-in and their Dispose;
that the Steam hull is in its port lot's native vector (docs/370 §206 says it was not, on EA IP).
