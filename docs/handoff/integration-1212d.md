# Handoff: merge/integration-1212d (2026-12-12, fifth agent: six branches merged; stopped at the context cap)

## NEXT: three branches to merge, in this order (compiled, tested and pushed per the coordinator, not checked here)
7. feature/far-buff-rule-1212 a93f7ae26 (contains far-search 10b704400; counters 9324-9329)
8. feature/event-crowds-1212 6e1c83d9a (contains desim-return ec7dd712c; counters 9308-9323)
9. bugfix/npc-party-far-1212 ca4abdfba (based on event-crowds e152166ff; the same Liveness rows in householdexempt sweep.ts and sites.json as 8: keep one copy)
Then compile again and run also farsimbuffs, eventcrowd, liveness, farsimring. repros.json: if the keyed merge refuses a branch as "reformatted",
rewrite that side with JSON.stringify(rows, null, 2) and run tools/merge-driver.ts on the three versions.

## In, in this order
feature/folds-1212d 7a6f711d7, bugfix/desim-return-1212 ec7dd712c, bugfix/far-tpgate-1212 141f53540, bugfix/far-rebuild-1212 494fda924,
bugfix/far-search-1212 10b704400, feature/recloud-auto-tests-1212 e129aabb6. Merge head 55b21c20f.
Missing: the three above, the 1212c final tip, the liveness branches.

## Reconciled by hand
- Counters: 9248-9250 were used twice (generic catch-up and desim return). The generic catch-up now uses 9330-9332. This is NOT in the
  shared reservation file yet (the main checkout was off limits): reserve `fixes-9330`, 3 slots, for generic-catchup-1212.
  Its queue on dev/feature/generic-catchup-1212 still names 9248-9250.
- Map from the code: 9248-9255 desim return, 9256-9290 far search and who, 9300-9307 far rebuild, 9330-9332 generic catch-up. Array 10000.
- far-buff-rule: an older version used 9289-9294, and 9289-9290 are far-search's. Check that a93f7ae26 really uses 9324-9329 only.
- FarSimT4.cs: Ft4Wake keeps the go-live log and the DsClaim after a failed rebuild; Ft4AgeOk has the occult rule. A rebuild with
  farrebuildunseen no longer overrides the footpath a search chose (sFt4AsPlaced), pinned in the farsimsearch selftest.
- FarTake.cs: the far census names an occult as occult, not as age.

## Compile and selftests
- ts3fixes: compiles after one fix (CloudedTeleportGate.cs:233 used GameObject without its namespace, from far-tpgate, never compiled there).
- ts3agent: compiles. ts3native: ts3native.asi and the test programs are built; the result of its selftest is in probe-out/i1212d/native.log.
- Selftests, once each, no mutants (logs probe-out/i1212d/st-*.log). Passed: farsimsearch, tpgate, directsave, frozenpageout.
- FAILED, not fixed, causes not established:
  - unloaddesim: source pin "farcensus: wired, changes nothing" (run.ts:112). Its regex wants LF line ends; check that first (CRLF checkout).
  - householdexempt: unlisted site in FarSimT4.cs, Ft4GoLog (from far-tpgate), the loop over the household's Sims. Read: it only measures
    a distance for a log line. List it as cls "read"; rerun, further sites may follow.
  - recloudtrigger: source pin "no Sim on the lot or heading there" (run.ts:50). Compare CloudedRecloud.cs around `why = RtNpcHold(lot)`
    with the lines desim-return (KoHold) and far-rebuild added there, and read the order in the code before changing the pin.
Not done: packages, registration, gate, queue pins.

## Switch names from the coordinator for `-on` (2026-12-12)
farsimbuffs, eventcrowd, npcpartyhost, clouddesimreturn, clouddesimwake, clouddesimtied, farrebuildunseen, farsimsearch, farsimring
(eventcrowd needs farsimring and clouddesimreturn). The list below adds what the far-Sim plan needs.

## Switch list for `-on` with the far-Sim set (plan: docs/handoff/far-sim-on-1212d.md on feature/far-sim-on-1212)
- Set on: kCloudedHbSailLive, kCloudedDesimReturn, kFarFirst, kFarSimFloor, kFarSimVisitT4, the tunable of `npcpartyhost` (name not checked),
  kClubKeep, and from the must-fix branches kFarRebuildUnseen, kCloudedDesimWake, kCloudedDesimTied, kFarSimSearch.
  The last four are this agent's proposal: the plan was written before those branches.
- ts3native.ini: `[Far] Surface=1`, else every far take is refused.
- Already on by default: kUnloadDesimFar, kUnloadDesimFarSave, kUnloadDesimFarWake, kCloudedSaveLoadNpc, kFarCareer, kFarRhL1, kCloudedRecloudAuto.
- Stay off: kFarSimOccult, kUnloadDesimFarBlock, kCloudedHomesKeepOccupied, kCloudedRecloudHomes, kDirectSimSave, kDirectSimItems, farsimshadow.
- kFarFirst still waits for the RX-9 sign-off (plan, section 0 and decision 2).

# Earlier handoff (fourth agent); its state and selftest list are older than the merges above
Base: 1212c @a3c216d4c + feature/clouded-recloud-trigger-1211. Version line still 348 (0.36.349-int1212d is free). Nothing staged or registered.

## State
- da5bd595e: ts3fixes compiles (exit 0). Distance settings built (docs/416 sec. 1c), homes / live time / cap as before (sec. 6).
- Household review of the failing checks, reasons in the commit text of da5bd595e. One code change: `CaArrive` returns early for NPCs only.
- Selftests on this code: NONE run (the 1212c gate asked for a quiet machine). Cases and mutants are written, anchors unchecked.
  Earlier results are for older code: cloudedarrive passed, the recloud run was ended at mutant 59 of about 150 with no failure.

## FIRST: selftests (next agent)
Start only when the 1212c gate agent (a3b019a3510e72714) says its full run is done, or `node tools/harness/track.ts status` shows a game job of 0.36.348-int1212c.
From the worktree, in the background, logs in `probe-out/`:
1. `node tools/selftest/recloudtrigger/run.ts` then `--mutate`
2. `node tools/selftest/frozenpageout/run.ts --mutate`
3. `node tools/selftest/householdexempt/run.ts` (8 sites reviewed and listed, 1 replaced; a text mismatch shows with `--list`)
4. `node tools/selftest/cloudedarrive/run.ts --mutate`, `node tools/selftest/rhcloud/run.ts`, `node tools/selftest/farsimshells/run.ts`
5. `node tools/selftest/recloud/run.ts` (limit 900 s or more)
Fix a wrong anchor or regex in the test; for a household-scope failure read the code first. Homes cases are source-shape checks with
mutants, not behaviour cases: RtNpcHold and the gates need game types.

## Homes: the two open cases
1. Resident arrives unseen without a go-home action: settled. The second pass queues its homes with the same op, `RcHarness("recloud:<id>")` (CloudedSecondMark.cs:195, home gate :135), and `CaState` treats a born and a re-clouded lot alike (CloudedArrive.cs:36-41), so `CaArrive` (:44) acts the same for both.
2. Does a tired Sim still choose home? Only partly [read in decompiled code]. At bedtime yes: GoHome's score adds the late-hour term from the Sim's sleep schedule, and town-wide autonomy reads no home object. Outside bed hours, a Sim choosing on a lot scores GoHome through the home lot's commodity map (bed, fridge, toilet), and that part is expected to be missing while the lot is out [inferred: not checked what the page-out does to the map]. So homes stay OFF in `-on` and ON only in `-homes`.
   Deciding game check: an exhausted resident at noon on a community lot, home out against home in: does GoHome get queued within the same time?
Still to prove in game: resident leaves, home goes out, resident comes back by foot, car, work and school, lot in before arrival, sleeps and eats there, inventory and bed ownership intact, resident count over a day equal to the control, save and reload with homes out, hh-out=0, no in/out cycling.

## After that: build agent
1. After the 1212c gate: merge `merge/integration-1212c` (37d117497 or newer) into 1212d, 3-way, then `feature/recloud-auto-tests-1212` (e129aabb6, the test queue).
2. Version line 0.36.349-int1212d; compile native (`native/ts3native/build.cmd <out>`), ts3fixes (`TS3_BUILD_DIR=<worktree>/build/int1212d nice -n 10 node tools/setup/build-fixes.ts`) and ts3agent.
3. Packages: standard, and the four the queues need: `-on` (`--on kCloudedHbSailLive=true,kCloudedDesimReturn=true`), `-homeskeep` (`-on` + `kCloudedHomesKeepOccupied=true`, the fallback of desim-return-1212, decided 2026-12-12), `-homes` (`-on` + `kCloudedRecloudHomes=true`), `-noauto` (both trigger switches off: `-on` + `kCloudedRecloudAuto=false`, `kCloudedRecloudHomes=false`).
4. Register `--lineage integration --no-repin`. Commit and hashes to the main agent, names to a4dc063995f63dda4. Tell that agent the line changes: status has `out-m= cam-m=` between `capped=` and `round=`; start and out lines end in `out-m= cam-m=`.
5. Selftest rerun of the list above on the merged code, then the gate.
Do not edit repros.json except through that merge.
