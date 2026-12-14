# Mod-removal save test: handoff (2026-12-14)

State: repros, queues and the verdict script are written, the test agent is built and registered (EA and Steam); **no game run yet**. `gate-check.ts` does not pass yet: it lacks the selftest stamp and mutation records, and against the default base (master) it also counts files this branch did not change.

Ready
- Queue 1: `save-removal-1-1214-ea.json` (Steam twin `-steam`): five loads, about 30 min [estimate]. It shows the loss of the released v0.3.4 against the unmodded reference. It stops at the first FAIL, because later jobs load the saves of earlier ones.
- Queue 2: `save-removal-2-1214-ea.json` (Steam twin `-steam`): needs the save `SaveRm-v034` and the two `srm-*-van` logs of queue 1. Replace `game-copy/PLACEHOLDER-savefix-*` by the registered set with the fix and add its version line to `logRequire` and `regexCases`.
- `save-removal-verdict.ts <van make log> <van day log> <arm make log> <arm day log> [--expect-lost]`: `--expect-lost` only for v0.3.4 without the mod. For the healed old save the make log is the log of `srm-resave-up`. The repro gates only cover plants and pregnancy alarms; the other alarm names are judged here.
- After the queue also run `save-names.ts` on each `SaveRm-*` save.
- A start needs a gate pass for this branch (`gate-check.ts`), because of `gateBranch`.
- Sim resets are counted only in jobs with the mod: `queue.ts` refuses `agentArm` without our mod. The verdict script lists them as not covered for the other jobs.
- Left out of queue 1 and 2: nothing, but food and pregnancy are optional setup steps; the verdict script says when they are not covered.
- The harness was changed for this: the preflight accepts `"asi": "none"`, and the dry run accepts a save that an earlier job of the same queue writes.

Done
- `save_census` (`mods/ts3agent/src/plugin/Handlers/SaveCensusHandlers.cs`), read only. `{clock:true}` returns only `minutes_run` (game minutes since the first call in this game). Fields: `alarms.by` (game class.method -> [count, household]), `alarms.ours_by`, `household_plants`, `household_plants_no_alarm`, `plants_double`, `plants[]` (state_n, progress, evaluated, alarms), `household_food`, `household_food_spoil_alarms`, `pregnant[]`, `household_pregnant_no_alarm`, `reset_household`, `reset_other`. Resets need job key `"agentArm": "sim_gone_load"`.
- `save-names.ts` taken from `test/chain-order-simple-1214`; it accepts VnInst and VnStart, self-check passes. On one old harness save it found no `Ts3Agent` name. That is one save, so the check must be repeated on the unmodded arm's save.
- The released v0.3.4 files are copied to `game-copy/rel034-ea169` and `game-copy/rel034-steam` (asi, ini, ts3fixes). The EA asi and ts3fixes and the Steam asi and ini are not registered in `builds.json`; add them with `tools/builds.ts add`. `rc-v034-*` and `earc-v034-*` are release candidates, not the released EA bytes.

Next
1. Build log: `srm-build.log` in the session scratch folder (script `srm-slot.sh` waits for the build slot, then builds into `build/assemblies-ea169` and `build/assemblies`). Fix compile errors, copy to `game-copy/ts3agent.package.save-removal-1214-ea169` and `-steam167`, register both.
2. Repros, before the first `sweep-*` entry. `repro.ts` has no variables, so one make entry per save name.
   - `save-removal-make-van`, `-v034`, `-fix`: base save `Baseline-BP` (docs/1016: holds none of our names). First step `autopilot {enabled:true, speed:"normal", dialogs:true}`, because `repro.ts` starts at ultra. Then, as in `tendskip-check`: `make_household` (couple, `empty_lot`), `switch_household`, `clock_hour` 11, `autonomy` off, `set_motive` 100. Then `garden_plant` (4 tiles), `add_platter`, `pregnancy_advance {to:"pregnant"}`, an order to tend the garden so a household Sim is busy, `save_census`, `save_game` as `SaveRm-<arm>`. All of it is a setup shortcut: label it so.
   - `save-removal-resave`: loads `SaveRm-v034`, census, saves as `SaveRm-up`.
   - `save-removal-day-lost` (v0.3.4 save without the mod): passes only if the loss shows, `household_plants_no_alarm` >= 1.
   - `save-removal-day` (all other loads): `household_plants_no_alarm` 0, `plants_double` 0, `household_pregnant_no_alarm` 0, `reset_household` 0. Both day repros: census, ultra until `minutes_run` >= 1440, census (log with a large `max`).
   - It is not known whether `add_platter` food has a spoil alarm. If the first census shows 0, food is not covered: report it, do not pass it.
3. Queue 1 (EA, then Steam twin): make-van, day on it, make-v034, removed (day-lost), kept (day, with the mod). Queue 2: resave, removed, make-fix, removed, kept. Jobs without the mod: `"asi": "none"`, `"ourMods": false`, no `iniBase`. Five loads each; a game day at ultra takes about 120 s (measured elsewhere), so about 30 to 35 min per queue [estimate].
4. Small verdict script with a self-check: per arm, names with a count before the save and 0 after the load, minus those also lost in the unmodded arm; growth step per plant against the unmodded arm; `save-names.ts` per save, with 0 `Ts3Agent` names in `SaveRm-van`.
5. `fix-repro-check.ts`, dry run, gateBranch, no gateWaived, regex cases.

Uncertain: the order in which `Sim` resets are counted against the household when the household is not set yet (an unknown one counts as household). Other hook frames than VnInst may still reset Sims in the fixed arm, so `reset_other` is reported, not gated. The birth alarm exists only for one game minute, so this test does not cover its loss.

## Gate state (2026-12-14 11:3x PHT, handoff at the token limit)
Done: agent built and registered (ea169, steam167); fix-repro-check ok; self-check cases for queue.ts/preflight.ts; selftest-pure.txt and gameplay-preconditions.csv rows. One full selftest-all was green except realism.ts (fixed by the csv row). --carry is refused (selftest-pure.txt is machinery), so a full run is needed on the FINAL head.
`gate-check --branch test/save-removal-1214 --base 427ceb565` still fails on, in this order (do all edits first, then ONE full selftest-all, then record mutations, then gate-check):
1. docs: a changed design doc with the words "pre-mortem" and "static review"; PLAN.md touched; docs/data/fix-ledger.jsonl touched.
2. mutation records: preflight.ts, queue.ts, save-names.ts, save-removal-verdict.ts (the last two have no // mutant: lines yet; add some, run gate-check.ts --run-mutants <file>, check git diff after).
3. queue save-removal-2-1214-*.json fail the dry run (PLACEHOLDER-savefix sets do not exist). Move both to a pending folder (git mv, not a delete) until the fixed set exists.
4. push with: git -c credential.helper= -c 'credential.helper=!f(){...};f' push dev HEAD:refs/heads/test/save-removal-1214
Game: no chain before 13:00 PHT; chain.ts cannot pass --from; order save2-1214, school on arm, removal1-1214 (env in the task brief).

## Handoff 2026-12-14 ~14:10 PHT (second agent, context cap)
Done and pushed: queue 2 (ea, steam) pinned to `ts3fixes.package.save-alarms-1214-ea169|steam167` + released v0.3.4 asi/ini (rel034), version line + `savenames: formatter hook refused` forbid with regexCases, `savesFromEarlierQueue` (dry run ok, exit 0; the audit line "P input-exists SaveRm-v034" is expected, queue 1 writes it); builds.json entries re-added with `builds.ts add` (digests); docs/1017-save-removal-test.md (pre-mortem + static review), PLAN.md, fix-ledger, `// mutant:` lines + extra self-check cases in save-names.ts and save-removal-verdict.ts. Full selftest-all was green on 352f851ac (514 PASS) but code changes below invalidate that stamp.
Update 14:20: queue.ts mutants 9/0 (record written with the --check, blob 7cdf853f98 unless queue.ts changes); the two verdict survivors ("lost names not judged", "bad reference passes") got cases in the last commit; rerun the verdict mutants after the selftest. Open (do in this order, no commit after the stamp):
1. Wait until `S/srm-mut2.log` shows MUT-DONE (a mutant run on save-removal-verdict.ts and queue.ts is running; do NOT edit those files before). Read `S/srm-mut2.log.v`/`.q` for SURVIVED. queue.ts must be run with `--check "node tools/harness/queue.ts --self-check && node tools/harness/queue-wiring-selftest.ts --self-check"` (that selftest is TIMING class, skipped by --defer-timing, and kills 5 old mutants).
2. save-removal-verdict.ts survivors (first run: 2): probable one = "bad reference passes": add in selfCheck `const empty = arm(line(c({ household_plants: 0 })), line(c(noOnce)) + line(c(grown))); assert.ok(!judge(empty, ok).pass, 'a reference without plants gives no pass');`. Find the other from the log and add a case that fails only because of it.
3. Commit + push (S/srm-push.sh). Then ONE full selftest-all via S/capped.ps1 with S/srm-st.sh (TEMP long path, TS3_EXE/TS3_LAUNCH unset, --defer-timing), then `gate-check.ts --run-mutants` for save-names.ts, save-removal-verdict.ts, preflight.ts, queue.ts (with the --check above), `git status` clean, then `gate-check.ts --branch test/save-removal-1214 --base 427ceb565`. Nothing committed after the stamp; no waiver.
4. Gate PASS: after stackdump-1214 chain ended, start chain `removal1-1214` (queues save-removal-1-1214-ea.json then save-removal-2-1214-ea.json) with env TS3_PROPAGATE=0 TS3_LAUNCH=ea TS3_EXE=Sims3Launcher.exe TS3_REF_DIR='C:\Users\RPantonial\IdeaProjects\sims-3-modernization\game-copy\assemblies-ea169'. 1 minute after start refresh probe-out/queue/player-record-saves.json in the main checkout from the new player-before manifest; after 3 minutes check the game process is up. Tell the coordinator when it starts.
5. After the run: save-removal-verdict.ts (van make/day, arm make/day; `--expect-lost` only for v0.3.4 without the mod; for the healed old save the make log is `srm-resave-up`) and save-names.ts on every SaveRm-* save (0 Ts3Agent names in SaveRm-van).
Not in the queues: the "0 lost" check line of SwapDelegatesCheck (a separate repro).

## Handoff 2026-12-14 14:40 PHT (third agent): this section replaces the "Open" steps above
Done: no mutant survivors; queue 2 lives on `test/save-removal-2-1214` (own worktree `.claude/worktrees/save-removal-2-1214`), pinned to `v035-saves2-1214-ea169|steam167`. First start of chain `removal1-1214` failed in job 1 at `garden_plant` ("the selected Sim is on no lot"): a repro fault, no result about v0.3.4.
Repro faults fixed (offline checks only, not yet proven in the game): Sims teleported to the home lot (`setup_sims`); summer and a warm-up first, because `Baseline-BP` is in winter and frost makes plants dormant; after `save_game` the repro waits for `save_in_progress` false; make jobs may take 18 min. The verdict fails when no reference plant grew.
What PASS needs: the make repro needs exactly 4 household plants, each with one growth alarm. Platter and pregnancy are optional steps: PASS is possible without them, the verdict then prints `not covered by this run: food, pregnancy`. Other alarm kinds are compared only when the save before the load has them; a kind that is absent before the save is not reported. So PASS proves plants, not every listed kind.
Next
1. `S/srm-all.log` (S = session scratch folder; run by `S/srm-all-slot.sh`: verdict mutants, full selftest-all, gate) must end with `gate exit=0`, and `S/srm-gate2.log` with GATE PASS. Commit nothing before the start.
2. Start from this worktree: `node tools/harness/chain.ts start removal1-1214 "<worktree>:tools/harness/queues/save-removal-1-1214-ea.json"`, env TS3_PROPAGATE=0 TS3_LAUNCH=ea TS3_EXE=Sims3Launcher.exe TS3_REF_DIR=<main checkout>/game-copy/assemblies-ea169 (Windows path). After 1 min copy `saves` of probe-out/queue/player-before/manifest.json into probe-out/queue/player-record-saves.json (keep its note); after 3 min check that Sims3Launcher.exe runs.
3. After job 1 grep its log for `"dormant"` on household plants: true means the growth part is hollow, stop. Also note whether `add_platter` and `pregnancy_advance` worked.
4. Queue 2: `S/srm2-slot.sh` runs its full selftest and gate (log `S/srm2-all.log`). Start it after queue 1 as chain `removal2-1214` the same way, from its own worktree.
5. Verdict script and `save-names.ts` on every `SaveRm-*` save. On the unmodded `Baseline-BP` `save-names.ts` already reports 6 generic words as types of ours (public, Holder, Mailbox, Counters, Target, AlarmManager): compare with that list, only names beyond it count.

## Update 2026-12-14 15:00 PHT (fourth agent)
- `save-removal-verdict.ts`: a load without the armed counter for Sims that start over (`agentArm: sim_gone_load`) now gives no verdict (exit 2); before, it passed without judging resets. Judge queue 1 with this script from branch `test/save-removal-2-1214`.
- Queue 1 arms that counter only in `srm-day-v034-kept`. Its load of the v0.3.4 save without the mod therefore gets no verdict. Queue 2 arms every load job and repeats the two unarmed loads of queue 1 (`srm-day-van-armed`, `srm-day-v034-removed-armed`); use those logs as reference and for v0.3.4.
