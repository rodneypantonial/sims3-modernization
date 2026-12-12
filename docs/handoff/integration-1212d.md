# Handoff: merge/integration-1212d (2026-12-12, fourth agent stopped at the context cap)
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
