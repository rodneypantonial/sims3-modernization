# 906: Slot spool, several small game jobs in one load

Author: Dalexlol (PR #893, 2026-12-04; §1-4 his text). Imported into this repo's harness 2026-12-04 (branch
`feature/slot-spool-1204`): his packing rules are the shared core in `tools/harness/spool.ts`; his Linux/Wine runner
(`spool-run.sh`, `spool.ts take/drive/finish`, `flock game.lock`, `sNNNN-run.sh`, `$TS3_RUNS`, `bu-run.sh`) was left out.
Here the queue key `"pack"` runs packs (§6). §1, §2 and §4 describe his rig and stay as reference; §3 applies to both.

Tools only (no game switch). Built from docs/901 §4.6. Agents with short repro jobs drop a job file into a spool instead of
holding `game.lock` for a 25-minute run of their own; one runner packs every compatible job into one game load, runs each
job's firings in turn, and gives each job its own result dir, verdict and `.done` marker. Plain solo runs
(`flock game.lock ./sNNNN-run.sh`) work as before.

Files: `tools/harness/spool.ts` (packer, in-game driver, verdicts, `--self-check`), `tools/harness/spool-run.sh` (runner:
`game.lock`, Bin pair check against `bak-s612-baseline/pair.sha256`, install, phasesoakr load, early quit, Bin pair and Mods
restore, `./bu-run.sh restore`, done markers). Paths below: `$RUNS` = `~/dev/ts3-runs` (env `TS3_RUNS`).

## 1. How to use it (agent side)

```sh
# 1. drop the job (one file per job, name <id>.job.json)
cat > ~/dev/ts3-runs/spool/s1450-foo.job.json <<'EOF'
{"id": "s1450-foo", "repros": ["observatory-stardust-msg"], "minutes": 2,
 "done": "~/dev/ts3-runs/s1450-foo.done"}
EOF
# 2. see the plan (nothing runs)
tools/harness/spool-run.sh --dry-run
# 3. start a runner in the background; it waits for game.lock and packs whatever is in the spool then
SPOOL_RUN=s1450 nohup tools/harness/spool-run.sh > ~/dev/ts3-runs/s1450-spool.out 2>&1 &
# 4. wait for your own marker (never for the runner's)
until [ -e ~/dev/ts3-runs/s1450-foo.done ]; do sleep 30; done; cat ~/dev/ts3-runs/s1450-foo.done
```

Every submitter starts its own runner. A runner that gets the lock after another runner already took its job finds the spool
empty and ends at once, so no job waits for a runner that never comes. Jobs that do not fit the load stay in the spool for
the next runner. `SPOOL_RUN` names the run log `$RUNS/<run>.log` and the marker `$RUNS/<run>.done` (written last, after all
job markers); take the run number from your own range.

## 2. Job file

JSON, `$RUNS/spool/<id>.job.json`. `~` and `$HOME` in paths are expanded.

| key | required | meaning |
|---|---|---|
| `id` | yes | `[A-Za-z0-9_.-]+`, unique; also the default result dir name |
| `repros` | one of | list of `tools/harness/repros.json` ids (from `repo`); each runs as `repro.ts run <id> --no-load [--set ...]`; repros with `loop` or save `menu` are refused (run those solo) |
| `steps` | one of | ts3agent steps `[{cmd, args?, waitS?, optional?}]`, sent in order; a firing passes when every non-optional step answers ok |
| `minutes` | yes | the job's share of the load, all firings together (packing budget; a firing stops at 1.5x) |
| `save` | no | save name without `.sims3`; default: the repros' save, or `any` (pure checks, steps that need only a world) |
| `world` | no | world for an `any` load, default `Sunset Valley.world` |
| `arms` | no | `[{name, set?: {switch: bool}}]`, at most two; default one arm `def`. Two arms A,B fire A,B,B,A (repro-loop.ts ABBA) per cycle; `set` = ts3fixes `patches` switches set before each firing (`--set` of repro.ts). ini / asi arms need a solo run |
| `repeat` | no | cycles, default 1 |
| `earlyfix` | no | ts3fixes switches on from the main menu for the whole load (`sw` or `sw:false`) |
| `verdict` | no | `{rule, must?, mustNot?}`. `rule`: `pass` (default; every firing passes), `fix` (two arms: every firing of the first arm FAILs and every firing of the second PASSes), `report` (PASS when all firings ran; counts only). `must` / `mustNot`: regexes over the job's whole output (repro.ts cuts step answers at 160 characters unless the step has `max`) |
| `resultDir` | no | default `$RUNS/spool-results/<id>` |
| `done` | no | marker path, default `<resultDir>/<id>.done` |
| `repo` | no | worktree whose `repro.ts` / `repros.json` run the repros, default the runner's worktree |
| `fixes` / `agent` / `native` | no | ts3fixes / ts3agent package, native dir with `ts3native.asi` + `.ini`; defaults `SPOOL_FIXES` / `SPOOL_AGENT` / `SPOOL_NATIVE` (see `spool.ts`); jobs pack only with the same three |

Results per job in its result dir: `firing-<n>-<arm>.txt` (full output), `fired.json`, `verdict.json`
(`{id, run, verdict, reason, loadJobs, loadOverheadMin, loadSavedMin}`). The `.done` marker holds one line:
`PASS|FAIL|VOID <id> (<run>): <reason>`. VOID = the job did not run in full (load failed, game died, Bin pair differed);
resubmit it.

## 3. Packing rules

Oldest job first seeds the load; each later job joins when it clashes with none of the jobs already in and the minutes still
fit (`SPOOL_MAX_MIN`, default 25). Clash: different saves (a job on `any` joins any save), different worlds on an `any` load,
different packages, an `earlyfix` switch on in one and `:false` in the other, an arm switch of one job set by another job's
arms or `earlyfix`, repros less than 150 m apart (numeric `area`, the `repro.ts run-many` rule) or in the same named area
(e.g. `"services"`), or a Sim shared between repros. `--dry-run` prints why a job waits. Jobs run one after another inside the
load (the agent mailbox takes one command at a time); a save load is paid once for the whole pack (`cycle.ts --save`).

## 4. Gain

Per packed job past the first, one game start + world load (+ save load) and one quit are saved. `summary.txt` in
`$RUNS/spool/taken/<run>/` and every `verdict.json` carry the measured overhead and the minutes saved against solo runs.
Smoke s1440 (2026-12-04; `observatory-stardust-msg` + `bowling-lane-wait`, pure checks, one Sunset Valley load, CI asi
ci-47036744316): both PASS with their own verdict and marker; game start to live idle 2.2 min, both jobs 13 s, quit 11 s,
so the pack saved one 2.4-minute start + load + quit against two solo runs, and one lock wait for the second agent. Bin pair
back at the s612 baseline after the run. Saves grow with the world (a Bridgeport or save load costs more) and with the
number of jobs per load; a solo `sNNNN-run.sh` also sits out its whole phase length unless its DRIVE quits early.

## 5. Checks

`node tools/harness/spool.ts --self-check` runs in `selftest-all`. Every fixture has a mutation proof: the same fixture is run
with its rule switched off and must then fail.

- Packing rules (his fixtures): area 150 m, named area, shared Sim, save / any-save joins, minutes cap, earlyfix conflict, arm
  switch against earlyfix, package / game start, oldest seeds; plus `fixesOn` counted as an arm switch.
- Refusals (§6.2): every forbidden kind refused, allowed fix-check shapes pass; regex cases for `FORBIDDEN_STEP`,
  `CLOUDED_KEY`, `ATLAS_FILE` against real step names and ini keys.
- Plan: consecutive same-group jobs pack, a clashing job runs solo, a job outside the group splits the run.
- Per-job log segmentation (`logCopy`), VOID on crash (rest of the load VOID + one solo rerun, relaunch copies only leave the
  pack, a solo rerun voids nothing).
- `queue.ts --self-check`: `pack` accepted on a fix-check job, refused on a timing / loadProfile job and on a bad group name.
- `preflight.ts`: check d (a `pack` job of a forbidden kind = FAIL).

## 6. queue.ts integration (2026-12-04)

**Only for its intended purpose: several short, independent repro / fix-check jobs in one game load.** Never for timing or
A/B jobs, clouded, Atlas slide / rebase / paging, load profiles, save-path tests or anything that needs a clean start.

### 6.1 How it works

- Job key `"pack": "<group>"` (`[A-Za-z0-9_.-]+`). At queue start `planPacks` (spool.ts) takes each maximal run of
  consecutive jobs with the same group and packs it with the §3 rules, in queue order (oldest first). Mapping: save = the
  job's save, game start = `queue.ts keyOf` (asi + sha, merged ini, packages, content, gameArgs, pin...: his package rule),
  arm switches = `profile.fixesOn` / `fixesOff` names plus the `patches` / `native_set` step args of the repro, minutes =
  `profile.minutes` or the repro's fixed waits (at least 1), cap 25. A load of 2+ jobs gets `packLoad "<group>#<n>"` and
  runs back to back; a job that fits no other runs solo (queue log: `pack <group>: <id> runs solo (<why>)`).
- A packed load runs on the docs/170 session reuse: one game start + load, then each job takes the game over. Between jobs
  the carry-over check runs (switches back to the load values, drift limits `REUSE_DEFAULTS`, `maxJobs` 25); a failed check
  or a FAIL row gives the next job a fresh load (never a queue stop: `onFail` restart). Packed jobs leave rewind groups
  (`rewind: false`).
- Allowed shapes: `run.repro` (repro.ts run --no-load) and `run.profile` with a `repro` and `noiseCheck: false`.
- Each job keeps its own row, verdict and FAIL: its own `ts3native.log` copy (the start-up part plus its own lines: byte
  offsets taken at its start, `logCopy`), so `logRequire` / `logForbid` / `nativeRequire` never see a neighbour's lines;
  ScriptError xmls count for the job whose start they follow (mtime since the job start; load-time errors land on the first
  job). Rows carry `pack: "<group>#<n>"` and `start: "reused session"` from the second job on.
- Crash or hang inside a pack: the rest of that load becomes VOID rows (`VOID: pack <g>#<n>: <id> crashed|hung before this
  job: run void, relaunched once solo as <id>-solo`), each followed by one solo rerun `<id>-solo` (`retryOf`). A known-cause
  or deadlock relaunch copy of the crashed job just leaves the pack. The crashed job's own row is the usual CRASH / FAIL.

### 6.2 Forbidden in a pack (spool.ts `packRefusals`; preflight FAIL, queue.ts refuses the queue)

| kind | refused when |
|---|---|
| run kind | anything but `run.repro` or `run.profile` with a `repro` (script, soak, routelock, menuMemory, ...) |
| timing / A/B / arms | `run.profile` without `noiseCheck: false`; `profile.ab`, `abOnFirst`, `fixedwork`, `untilCompares`, `travel`, `loadWorld`, `quitJobs`, `story`, `repros`, `rewindNext`; `releaseDefaults` on a timing job; a repro with `loop` (arms / stop rule) |
| load profile | `loadProfile`, `loadKind` |
| Atlas slide / rebase / paging | `atlasSet`, `atlasRequires`, an Atlas `extraAsi` or `modSet` (`/atlas/i`) |
| clouded | any ini or extraAsi ini key matching `/cloud|^PagedLots\.|^Rings\./i` |
| save / reload / clean start | `saveMatrix`, `quitsGame`, `expectHang`, `crashHunt`, `run.saveReload` / `matrix` / `age`, a menu start, repro steps `save_game`, `save_watch`, `load_save`, `load_world`, `fresh_world`, `main_menu`, `enter_play_flow`, `switch_household`, `uni_move_in`, `travel_*` |
| rewind | `rewindRequire`, `run.rewindGames`; `reuseSession` (pack sets its own) |
| worldimage | `run.worldimage` |

### 6.3 Smoke queue

`tools/harness/queues/spool-smoke-1204u.json` (written, preflight 0 FAIL, dry-run; NOT armed): `burnt-tile-floor-on`,
`fire-greet-lockout`, `junglegymexitqueue-check` (all PASS solo on 11-17 / 11-21 / 11-23) packed into one Baseline-SV-Spring
load on master set m1204u (21 min of jobs). Pass: three own PASS rows, jobs 2-3 `start: reused session` with a clean
carry-over line, one game start in the queue log, household counters `autliveseen_hh_post<1,householdtoo_lift<1` per job,
`scriptErrorsMax: 0`.
