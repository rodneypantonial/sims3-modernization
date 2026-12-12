# Handoff: merge/integration-1212d (2026-12-12 evening, sixth agent: far-Sim merge complete, ready to take over)

**Code tip: f06dbe4df** (pushed to dev; the only commit after it is this handoff). Nothing is staged, registered or gated. The version line is
still 348; 0.36.349-int1212d is free.

## In, in this order
feature/folds-1212d 7a6f711d7, bugfix/desim-return-1212 ec7dd712c, bugfix/far-tpgate-1212 141f53540, bugfix/far-rebuild-1212 494fda924,
bugfix/far-search-1212 10b704400, feature/recloud-auto-tests-1212 e129aabb6, feature/far-buff-rule-1212 a93f7ae26 (merge e6ce83d3f),
feature/event-crowds-1212 6e1c83d9a (merge 5198ed33d), bugfix/npc-party-far-1212 ca4abdfba (merge f300e40bf).

## Missing (trial merge against f06dbe4df: text conflicts only in the files named, the content is not reviewed)
- merge/integration-1212c: base here is a3c216d4c, its tip was e8cb1eca9 at 21:15 PHT (14 commits ahead) and its gate was still open.
  Take the final tip. Conflicts: PLAN.md, householdexempt/sites.json.
- feature/festival-repro-1212 85929ace7, feature/liveness-ratio-1212 2d3f562b2, feature/liveness-release-gate-1212 5727ddc73. Conflict: PLAN.md each.
sites.json: one row per line, as many rows as the code has sites; keep the rows of both sides, one copy of a row both sides added.

## Compile and selftests (code of f06dbe4df)
- ts3fixes and ts3agent compile (exit 0, build/int1212d, logs probe-out/i1212d/fixes3.log and agent3.log). ts3native: its selftest printed
  "selftest ok" on 293a74650; none of the three merges after that touched native code.
- Passed, once each: unloaddesim, householdexempt, recloudtrigger, farsimsearch, tpgate, directsave, frozenpageout, farsimbuffs, eventcrowd,
  liveness, farsimring. No `--mutate` run. selftest-all has not been run.
- The three that failed before were outdated pins, not wrong code; the proof for recloudtrigger is in the commit text of f06dbe4df.

## Counters
Map from the code, no slot used twice: 9248-9255 desim return, 9256-9290 far search and who (reserved to 9299), 9300-9307 far rebuild,
9308-9323 festival crowd, 9324-9329 far moodlets, 9330-9332 generic catch-up, 9333-9339 free. Array 10000.
`fixes-9330` (3 slots) is reserved in the shared file of the main checkout (not committed there, like the other reservations of today).
Use the tools/registry.ts of this branch for reservations: master's version does not know the block 9200-9999 and refuses.
The queue on dev/feature/generic-catchup-1212 still names 9248-9250.

## Switch list for `-on` (tunable names checked in Fixes.cs / Instantiator.cs; all default off)
- farsimbuffs kFarSimBuffs, eventcrowd kEventCrowd, npcpartyhost kNpcPartyHostWake, clouddesimreturn kCloudedDesimReturn,
  clouddesimwake kCloudedDesimWake, clouddesimtied kCloudedDesimTied, farrebuildunseen kFarRebuildUnseen, farsimsearch kFarSimSearch.
- **farsimring has no tunable and no default case in Fixes.cs, and farfirst does not turn it on.** `--on` cannot set it: only the agent's
  runtime switch can. eventcrowd and farsimfloor do nothing without it. Open: give it a tunable (or tie it to farfirst) before the `-on` package.
- From the far-Sim plan (docs/handoff/far-sim-on-1212d.md): kCloudedHbSailLive, kFarFirst, kFarSimFloor, kFarSimVisitT4, kClubKeep.
  kFarFirst still waits for the RX-9 sign-off (plan, section 0 and decision 2).
- ts3native.ini: `[Far] Surface=1`, else every far take is refused.
- Already on by default: kUnloadDesimFar, kUnloadDesimFarSave, kUnloadDesimFarWake, kCloudedSaveLoadNpc, kFarCareer, kFarRhL1, kCloudedRecloudAuto.
- Stay off: kFarSimOccult, kUnloadDesimFarBlock, kCloudedHomesKeepOccupied, kCloudedRecloudHomes, kDirectSimSave, kDirectSimItems, farsimshadow.

## Next
1. Merge the four missing branches, 3-way, and compile again. 2. Settle farsimring. 3. Version line, packages, registration, full selftest, gate
("After that: build agent" below; its package list is older than the switch list here).

## Reconciled by hand
- FarSimT4.cs: Ft4Wake keeps the go-live log and the DsClaim after a failed rebuild; Ft4AgeOk has the occult rule. A rebuild with
  farrebuildunseen no longer overrides the footpath a search chose (sFt4AsPlaced), pinned in the farsimsearch selftest.
- FarTake.cs: the far census names an occult as occult, not as age.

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
