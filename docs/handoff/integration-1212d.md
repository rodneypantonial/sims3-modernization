# Handoff: merge/integration-1212d (2026-12-12, second agent stopped at the context cap)
Base: 1212c @a3c216d4c + feature/clouded-recloud-trigger-1211. Version line still 348 (0.36.349-int1212d is free). Nothing compiled, staged or registered after this commit.

Done
- "save gate" pin corrected. `recloudtrigger/run.ts --mutate`: 83 killed, 0 survived; plain run ok (43 shape checks).
- NPC gap closed in code (docs/416 section 1): RtNpcHold in pre-check, facts and commit; a triggered job cancels no route, object user or arrival.
- Occupied lots are "wait" in the scan (no household walk); "(retry)" refusals cool down 30 s.

Next
1. Compile ts3fixes first: this commit is NOT compiled. Then selftests recloud (result still open), frozenpageout, householdexempt (the old ud line is removed from sites.json; new lines may need pins), cloudedarrive, recloudtrigger.
2. NPC homes, switch kCloudedRecloudHomes (tuning default as kCloudedRecloudAuto: Instantiator.cs, Fixes.cs switch, build-fixes.ts TUNING_XML; check queue.ts and PatchHandlers.cs):
   - scan: npcHome = home && switch off. When v is kReady and the lot is a home: kSkip unless Cb2HomeGate(lot, kCloudable, hh) is kCloudable (it walks the lot's objects, so only for ready lots).
   - pre-check: same gate; needs UdOn() and p.RefsKnown; DesimClear = kYes when the household walk does not reach the lot (as RcFacts); refuse a household-scope Sim whose LotHome is the lot (RkExemptSimOn). Also ask the live-scan rule Decide(f, vacant, VnOn()): a home it refuses (tomb or shell) would page straight back in.
   - RtNpcHold already ignores LotHome alone, so residents who are away do not hold the home. The job accepts homes through RcFacts / ClearArea, which finds nobody to clear.
3. In/out protection: minimum live time after a page-in (hook the success path of CbPageIn, also when memory is tight; force may waive it) and a maximum of outs per lot and hour (list of out times in RtAfter; force keeps it). Print n= and the capped count in the "out" line and in status.
4. Version line, compile native, ts3fixes, agent; mutants for 2 and 3; register -on, standard and a variant with both trigger switches off (--lineage integration --no-repin).
Another agent writes the test queue; do not touch repros.json.

Return path of residents, read in code, not run
- Sim.MakeSimGoHome hook (UdHooks.GoHomeHook) and the SimDescription.Instantiate hooks call BeforeEnter: page-in before the Sim is sent or made.
- Any other GoHome (Occupation, School, Autonomy, CarOwnable create it directly) targets the home Lot: UdHeading is true, CbScan (once a second) -> UdLive -> ClearArea -> Classify gives kPageIn, the lot goes on the must-load list. This also covers the way home from a rabbit hole.
- Arrival without such a target: CaArrive. An unseen NPC is offered to far-Sim first when unloaddesimfar is on, else the lot pages in. For a resident at its own home this can take the Sim away: decide whether CaArrive should page in when sim.LotHome == lot.
- Not checked: how EA scores GoHome for a tired Sim while the home is out (Autonomy.cs near line 2350), and what GoHome does in the up to 1 s before the page-in.
A game run must prove: resident leaves, home goes out, resident comes back by foot, car, work and school, lot is in before arrival, sleeps and eats there, inventory and bed ownership intact, resident count over a day equal to the control, save and reload with homes out, no household lot out (hh-out=0), no in/out cycling.
Running processes: none.
