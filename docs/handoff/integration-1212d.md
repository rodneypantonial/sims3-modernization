# Handoff: merge/integration-1212d (2026-12-12, third agent stopped at the context cap)
Base: 1212c @a3c216d4c + feature/clouded-recloud-trigger-1211. Version line still 348 (0.36.349-int1212d is free). Nothing staged or registered.

## State
- f8346537f compiles without errors. This commit (homes, live time, out cap) compiled too, before a one-line re-insert in Fixes.cs (the first edit damaged non-UTF-8 comment bytes there; edit that file as latin1 only). Compile again first.
- Build: `TS3_BUILD_DIR=<worktree>/build/int1212d`, `nice -n 10 node tools/setup/build-fixes.ts`, log in `probe-out/bf.log`.
- Selftests: NONE finished. `recloud` always runs its ~150 mutations and needs over 200 s: give it 900 s. The run started at the end writes `probe-out/st-recloud.log` (last line `recloud exit N`). Not run: recloudtrigger, frozenpageout, householdexempt, cloudedarrive.
- `recloudtrigger` will need its "pre-check: RecloudDecide + HeldGate" shape adapted (lines were put between HeldGate and the return).

## Built here, no selftest cases or mutants yet
- Switch `cloudedrecloudhomes` / tuning `kCloudedRecloudHomes`, default FALSE (Instantiator, Fixes, TUNING_XML, PatchHandlers, fix-repro-check). Needs cloudedrecloudauto, cloudedrecloud and unloaddesim.
- Scan: a ready home passes `Cb2HomeGate` or is skipped. Pre-check: the same gate, `RkExemptSimOn`, DesimClear only when the household walk does not reach the lot, then the live scan's `Decide`. Nobody is de-simmed (`RtNpcHold` at pre-check, facts and commit).
- `RtIn` in `CbPageIn`'s success path: 300 s minimum live time (`kMinLiveS`; op `now` waives it). At most 3 outs per lot and rolling real hour (`kMaxOutsHour`; `now` does not waive it). Both [inferred]: docs/51 §843 is reserved, its text is not written.
- Log, prefix `ts3fixes: recloud-auto: `: `lot=0x.. out home=0|1 n=N hour=N answer=..`; `in lot=0x.. home=0|1 n-out=N n-in=N out-s=N why=..`; `pre-refused lot=0x.. home: <reason>`. Status: ` homes= home-outs= ins= live-wait= capped=` stand between `stale=` and `round=`, because existing regexes need `hh-out=0 last `. Agent a4dc063995f63dda4 was first told "before last"; correct that.

## Next: distance tunables (Rodney's decision, comes before the homes tests)
Default stays 370 m; the goal is that every lot we want to cloud goes out and comes back safely. Design, not built:
- `kCloudedRecloudDistance = 370f`, `kCloudedRecloudCamDistance = 390f` (Instantiator, TUNING_XML). Missing, NaN, infinite or <= 0 gives the default; larger values are used as they are.
- Household lower bound: `PreloadCore.InM(farM, false)` (310, the preload ring pages in) + `kStampMarginM` (20) = 330.
- Camera lower bound: `max(PreloadCore.InM(farM, true) = 330, CldCamNearM())` + 20 = 350. `CldCamNearM` (CloudedCensus.cs, docs/1007) follows the Lot LOD distance and gives 456 m at LOD 300 (Apex LotDetailRange), so today's fixed 390 is inside the page-in ring there: a lot can go out and come straight back. Read the bound at use, not once.
- A raised value gets one log line per world (again when the bound changes). The `start` line gets ` out-m=N cam-m=N` at its end, the status line the same fields before ` round=`.
- Replace the farM arguments of `Far`, `Near`, `CamNear` in RecloudTriggerCore.cs. Callers: CloudedRecloudTrigger.cs (scan), CloudedRecloud.cs near lines 644, 669, 678 (stamp: same values, minus the 20 m margin).
- Selftest: default, bound, invalid (NaN, 0, negative), larger, camera ring over 390, each with a mutant.

## Homes: the two open cases
1. Resident arrives unseen without a go-home action: settled. The second pass queues its homes with the same op, `RcHarness("recloud:<id>")` (CloudedSecondMark.cs:195, home gate :135), and `CaState` treats a born and a re-clouded lot alike (CloudedArrive.cs:36-41), so `CaArrive` (:44) acts the same for both.
2. Does a tired Sim still choose home? Only partly [read in decompiled code]. At bedtime yes: GoHome's score adds the late-hour term from the Sim's sleep schedule, and town-wide autonomy reads no home object. Outside bed hours, a Sim choosing on a lot scores GoHome through the home lot's commodity map (bed, fridge, toilet), and that part is expected to be missing while the lot is out [inferred: not checked what the page-out does to the map]. So homes stay OFF in `-on` and ON only in `-homes`.
   Deciding game check: an exhausted resident at noon on a community lot, home out against home in: does GoHome get queued within the same time?
Still to prove in game: resident leaves, home goes out, resident comes back by foot, car, work and school, lot in before arrival, sleeps and eats there, inventory and bed ownership intact, resident count over a day equal to the control, save and reload with homes out, hh-out=0, no in/out cycling.

## After that
1. Selftest cases and mutants for homes, live time and cap (`LiveLeftS`, `CapLeftS`, `InHour`, wiring of `RtIn`, the gates, the switch).
2. Version line 0.36.349-int1212d; compile native, ts3fixes, ts3agent. Packages: standard; `-on` (`--on kCloudedHbSailLive=true`); `-homes` (`-on` + `kCloudedRecloudHomes=true`); `-noauto` (`-on` + `kCloudedRecloudAuto=false`). Register `--lineage integration --no-repin`. Commit and hashes to the main agent, names to a4dc063995f63dda4.
3. docs/416 (sec. 6 homes, distance), docs/51 §843, PLAN.md, fix ledger.
Another agent writes the test queue; do not touch repros.json.
