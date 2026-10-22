# 170. Faster tests

Rodney 2026-10-22: cut test time. Other sections of this doc come from other agents; this file was created with §3 only.

## 3. Adaptive waits per firing

Built and self-checked; **no game run yet**. Loop repros used fixed waits after each firing (`waitS` 20-45 s), sized for the slowest arm. A firing now ends when its effect is done.

**Step format** (`tools/harness/repro-loop.ts`, any step, plain or loop body):

- `waitUntil`: one condition, a list (all must hold), or `{on: ..., off: ...}` picked by the arm in the step note (`fire off #3`). Conditions:
  - `{counter: name | [names], rises?: n, of?: name, slack?: n}`: ts3fixes counters (agent `patches`, summed for a list) rose by at least `n` (default 1) since just before the step. With `of`, the rise must also reach `rise(of) - slack` while `rise(of) > 0`: a sliced pass has caught up with what was queued.
  - `{quiet: ms, iterMs?: 100}`: no sim iteration of `iterMs` or more for `ms`. The runner sends back-to-back agent `ping`s (50 ms apart). The mailbox answers once per sim tick on the sim thread (`Mailbox.Poll`), so a ping's round trip spans the iteration in progress [verified by reading `Mailbox.cs`; live check I-170-31]. No new native counter is needed. Quiet counts from the step's return, so `minS` must cover any alarm delay.
  - `{taskDone: name}`: the stutter profiler's task records through `io.taskDone`. The API is there, but profile-world does not wire it yet and no repro uses it.
- `maxS` (cap, required) and `minS` (floor). The step ends at the first poll where every condition holds and `minS` has passed (`signal`), or at `maxS` (`cap`).
- `between: "normal" | "fast"`: the step's wait runs at ultra, then this speed is set again. This is only for setup between firings whose effect does not depend on wall time, never for a firing. No current repro uses it. The route repros already run at ultra throughout. The hitch repros fire at normal speed, and their between-firing steps (`patches` 1 s, `strand_many` 3 s) are fixed agent-side waits, not sim time, so ultra would save nothing.

**Wrong-arm risk:** the next firing starts only after the signal or the cap, never earlier. Each adaptive step logs `firing #n done after X s (signal|cap) [note]`. A capped step's effect may run into the next firing: the loop's stop line adds `N steps capped`, and `hitch-ab.ts --scenario` lists every capped step per run so its window can be checked. `maxS` is the old `waitS` everywhere, so a capped firing takes no longer than before. `waitS` stays in each step as the fixed wait for runners that ignore `waitUntil`.

**Step-level API:** `runStep(step, io, read?)` reads counters, runs the step, waits, and returns `{r, secs, why, rises}`. `runLoop` uses it, so `bp-overwatch-ab-loop2` (loop form) gets adaptive waits now. **Hand-written repros (all the others below) need one line in `profile-world.ts`** (owned by another agent's open change): replace `await reproStep(s); if (s.waitS) await sleep(s.waitS * 1000);` with `await runStep(s, { ag, step: reproStep, sleep, now: Date.now, halted: () => stopped || Date.now() >= at(secs) });`. Until that lands they keep their fixed `waitS`. Their windows stay at `--minutes` until they move to `loop` form with a stop rule (docs/168 §6); only then does the shorter firing shorten the job.

**Signals per repro** (counters verified by reading `mods/ts3fixes/src`; times [inferred] from 1 sim-minute ≈ 1 s at normal speed (I-170-32), docs/147 tick counts and the docs/169 loop notes):

| repro | firing step | signal off / on | old s per firing | new s per firing (est.) |
|---|---|---|---|---|
| `hitch-stuckcheck-loop`, `-check` | `StuckCheckNow(0, 3)` | quiet 3 s / `stuckcheckasync_run + _dropped` caught up with `_queued`, + quiet 3 s; minS 4, maxS 20 | 24 (arm 1 + strand 3 + 20) | ~9-11 |
| `hitch-easpread-lots-*` | `EaSpreadNow("lots")` | quiet 3 s / `easpread_lots_passes` or `_stopped` +1; minS 4, maxS 23 | 24 | ~5-6 |
| `hitch-easpread-pets-*` | `EaSpreadNow("pets")` | quiet 3 s on both arms (with full pools ours adds no counter); minS 4, maxS 23 | 24 | ~5-6 |
| `hitch-easpread-decay-*` | `EaSpreadNow("decay")` | quiet 3 s / `easpread_decay_passes` or `_finished_early` +1; minS 4, maxS 23 | 24 | ~5-6 |
| `hitch-errortrap-*` | `ErrorTrapSpreadNow` | `etspread_passes + etspread_theirs` +1 on both arms; minS 2, maxS 23 | 24 | ~3-7 |
| `bp-overwatch-ab-loop`, `-loop2` | `OverwatchSpreadNow("all", 1)` | `owspread_theirs` +1 and quiet 2 s / `owspread_types_run` caught up with `_scheduled` minus 1 (the inventory type counts in `_inv_passes`, or not at all with its setting off); minS 3, maxS 45 | 46 | off ~4-5, on ~23-25 (22 types 1 sim-minute apart) |
| `route-stuckcheck-reset-loop` | `stuck_check_fire` | stuckcheckasync caught up + quiet 4 s (both arms; the job turns `stuckcheckasync` on); minS 4, maxS 28 | 31 | ~12-15 |
| `route-queuefull-replan-loop` | `build_mode off` "exit on/off #n" only | quiet 3 s; minS 3, maxS 10. The home leg stays fixed: its Sims walk through doors, and their replans must not reach the next arm | ~40 per loop | ~33-35 |
| `route-nopath-crowd-loop` | `crowd_unreachable` | quiet 4 s; minS 6, maxS 18 (home leg fixed) | 32 | ~20-24 |
| `route-sv-seacheck-freeze` | `stuck_check_fire` | stuckcheckasync caught up + quiet 4 s; minS 4, maxS 30 (walk to the sea lot stays 40 s fixed) | ~72 | ~50-55 |

The 20-firing hitch loops drop from ~480 s of firings to ~100-220 s. In loop form with a stop rule, a 10-per-arm job would end at ~3-5 min after the lead-in instead of 10 min.

**Known limits:** quiet cannot tell "done" from "between slices" for a pass that is sliced into ticks under `iterMs`, so sliced on-arm passes use a counter as well. In Overwatch, if `CleanupInventory` holds the last slot and its setting is on, the on-arm firing ends one type (~1 s) early. Exceptions in the stuck-check drain count twice (`run` and `dropped`), so a firing can end that many checks early. `quiet` pings add ~20 agent calls per second on the sim thread while a firing waits (I-170-34).

**Checks [verified]:** `node tools/harness/repro-loop.ts` uses a fake game with a clock, counters as functions of time, and slow iterations that hold a ping until they end. It covers the counter signal, the minS floor, the cap and its log line, `of` with and without `slack`, `of` with nothing queued, counter lists, quiet with slow iterations above and below `iterMs`, combined conditions, on/off by note arm, a missing arm, `between` speed calls, `taskDone` with and without `io.taskDone`, loop capped counts in the stop line, validation, and all 178 adaptive steps in `repros.json`. Also run: the old loop fixtures unchanged, `hitch-ab.ts --self-check` (`cappedSteps`), `queue.ts --self-check`, and `queue.ts overwatch-loop2.json --dry-run`. Not checked in game: ledger §273.
Sections 1-3 come from another agent (created here with §4 only).

## 4. Release check in hours: `tools/release-check.ts`

**Built 2026-10-22, static only: self-check, queue generated, `queue.ts --dry-run` ok on a scratch copy with the derived repros installed; never run in game.** Ledger §274.

Rodney 2026-10-22: a release should be checked in hours, not a night. The v0.1.4 `release-validate.json` ran 46 fixed jobs (~8 h) whatever changed. `release-check.ts` builds the queue from what changed since the previous release instead.

```
node tools/release-check.ts <prev tag|commit> [--features id,id] [--asi game-copy/ts3native.asi.rel020] [--min-counters 98] [--out file] [--write] [--install-repros]
node tools/release-check.ts --self-check
```

- **Ship set:** `--features` = the previous release's on features plus these ids. Without it, the features the repo `ts3native.ini` and ts3fixes tuning have on now (the state after `release-features.ts --write`). With `--features` set and different from the repo defaults, jobs carry ini and `fixesOn` overrides. The final run comes after `release-features.ts --write` and has none.
- **Previous release:** a tag or commit. Tags missing locally resolve through `feature-repros.json` `releases` (`v0.1.4` = `d6ff7a91`, the commit the v0.1.4 asi was built from; no git tags exist in the private repo).
- **Changed:** `git diff <prev> HEAD`. A feature counts as changed when one of its `paths` changed, or when a changed line of the shared files (`ts3native.cpp`, `ts3native.ini`, `Fixes.cs`, `Instantiator.cs`) matches its `match` regex. Selftest, `-test` and `-fake` files never count. A feature new in the ship set always counts as changed.

### Parts

| Part | What | Jobs | Pass |
|---|---|---|---|
| a smoke | BP/IP/SV, 6 min play each, release ini + measurement logging of `tool-check.json` (HitchAttr, RouteJobPhases, fallback log), `cameraPan`, seed 12345, no samplers | 3, always | 0 crashes or watchdog lines, version, `asyncStarted > 0`, the docs/RELEASE.md tripwires 0, route fails within 10% of v0.1.4 `*-rel-play` |
| b save matrix | `bp-rel-matrix` (shipped mode) + `bp-rel-travel-france` from release-validate.json | 2, always; SV/IP matrices and the other 5 trips come back in part e via `@save` when a save-path feature changed | as release-validate (every case PASS) |
| c fix on | per shipped feature that is new or changed: its forced repro with the fix **on only**. Loop repros (hand-written ABBA or `loop` format) become a fixed-count loop: arms `[on]`, `until {events: 6}`. Switches of features not shipped are forced to their off value; the target and other shipped switches go on. Plain forced repros run as they are for their minutes. | one per feature that has a repro | no crash, the stop line, counters rose (`fixesRequire` with `{n}` = on firings, `nativeRequire` per feature). Hitch lines that do occur should name the fix's task (`StuckCheckDrain`, `ErrorTrapSpreadNow`); read them with `hitch-ab.ts --scenario`. This is not a FAIL rule: a working fix leaves no hitch line. |
| d bundle A/B | per loop repro used in part c: all new ship-set switches flipped together (`$on` in one `native_set` + one `patches` arm step), ABBA, `until {perArm: 10}` (docs/168 §1 `MIN_EVENTS`, fixed before the run) | one per source loop repro | no crash, no tripwire, stop line; read per arm with `hitch-ab.ts --scenario`; on not worse than off beyond the docs/136 null |
| e rare | the release-validate.json jobs of shipped features whose code changed (`rare` per feature, groups `@route`, `@crowd`, `@water`, `@lifecycle`, `@unseen`, `@save`), sorted by save | by change | as release-validate |
| f soak | BP 45 min natural play, no repro | 1, always | no crash, 0 watchdog lines, stuck Sims within docs/TESTING.md; read real hitches (`hitch-ab.ts`, docs/161), `freeze-report.ts`, VAS growth from the row's commit/private/largest-free before -> after |

Derived repros are named `rc-on-<feature>` and `rc-ab-<source repro>`. `profile-world.ts` reads repros only from `repros.json`, so `--write` puts them in `tools/harness/release-check-repros.json` and `--install-repros` splices them as one block at the end of `repros.json`. The splice is text-only (the file is hand-formatted; nothing else is rewritten), and a rerun replaces the block. Install on the release branch when nobody else edits `repros.json`. `queue.ts` refuses a job whose repro is missing, so a queue run before the install fails at start and runs nothing.

### Feature map: `tools/harness/feature-repros.json`

Per feature: `on` (ini keys / tunables; ids that are in `release-features.ts` take them from there), `native` / `fixes` (runtime switch names, used for the loop arms and `fixesOn`), `values` (caps such as `synccapus`, never flipped by `$on`), `paths`, `match`, `repro` (+ `minutes`, `noEnv`, `onEvents`, `bundlePerArm`), `nativeRequire` / `fixesRequire`, `task`, `rare`, or `needsRepro` with the reason. 41 features: the v0.1.4 base (GC, WaterJps, Decompress, SaveWrite, LotRemoveGuard, OptsInit, RouteAsync, RouteGate, Discourage, the ts3fixes fixes on since v0.1.3/4), every release-features.ts candidate, the bundle fold-ins (earlyout, tailunlock, replandedupe, h2, legreplanskip, bouncerskip, idlememo) and stuckchecknear/failrepeat. The mapping is [inferred] from the docs per feature and the release-validate job notes. A wrong path or regex only moves a job between run and skipped; the tool lists both.

**Needs repro** (no forced repro; covered by smoke, soak and bundle only): gc, decompress, savewrite (the save matrix is its repro), lotremoveguard, optsinit (every load), routegate (every route repro passes the gates), tailunlock, h2 (counted in crowd route runs, v015-allon-verify), unseenenv/unseenmotives/unseenbroadcast, legreplanskip, bouncerskip (needs a velvet-rope venue), idlememo, ts3fixes-v014. **Plain repro, no fixed-count loop** (part c runs for fixed minutes, part d cannot use it): waterjps, discourage, deferfootprint (`pet-guard-cancel`), destroypark (`rt-s2b-sweep`), slotenabledro (`steer-crowd`), avoidro (`avoid-crowd`), unseenthrottle (`unseen-crowd-far`), farthestsorted/indoorcap (`candidate-loops`), replandefer/replanspread (`replan-buildbuy-crowd`).

### Estimate for v0.1.5 (`node tools/release-check.ts v0.1.4 --features slotenabledro,unseenthrottle,stuckcheckasync,errortrapspread`, the suggested set of docs/RELEASE.md)

Changed since v0.1.4 in shipped code: `savewrite.cpp` (Apex stand-down), `routegate.cpp` (docs/165 F1 lock fast path on every gate release, Gate0RO/TailUnlock hooks), `discourage.cpp`, `rtsites.cpp`, ts3fixes `RouteFixes.cs`/`ScriptHotSpots.cs`, RouteAsync lines in `ts3native.cpp`.

| part | jobs | est. min | source |
|---|---|---|---|
| a smoke | 3 | 23 | measured overhead |
| b save matrix | 2 | 19 | matrix [inferred]: 3.3 min for 9 cases + 2 reload loads (4.7 min each), each measured apart; travel measured |
| c fix on | 6 | 43 | [inferred] from step waits + measured overhead |
| d bundle A/B | 3 | 40 | [inferred] from step waits |
| e rare | 26 | 230 | measured (v0.1.4 release-validate rows) |
| f soak | 1 | 47 | measured overhead |
| total | 41 | 402 (6.7 h) | profile overhead 1.7 min/job, median of the v0.1.4 release-validate rows |

With all 14 bundle candidates (`v015-bundle-ab.json` list): 48 jobs, ~8.0 h (c 11 jobs, d 5 jobs). Parts a-d + f alone take **~2.9 h**. Part e is large for v0.1.5 because the shipped routing gate code changed under every route path (`@route`) and the save write path changed (`@save`). A release whose shipped code is unchanged runs a + b + f (~1.5 h), plus c + d for its new features. Measured times come from `docs/data/results/*-queue-*.md` (PASS rows) and `*-save-matrix.md` runs with 9 or more cases. Loop jobs are estimated from their step waits; they end at the stop rule, and the cap is 1.5x that.

Order: a, b, c, d, e (by save), f. Split with `--only` if the day is short: a-d + f first, then e. Part d is a timing read: clean night only, as every A/B (clean-night rule). a-c, e and f are correctness and may run in the day.

### Coverage against the 46-job release-validate.json (for the v0.1.5 set above)

| Not run | Why acceptable / what replaces it |
|---|---|
| `*-rel-play` (12 min x 3) | smoke a (6 min x 3) + soak f (45 min BP): same pass rules, longer total play on BP, shorter on IP/SV |
| `bp-rel-stuck-unseen` (15 min) | soak f has the stuck Sims rule over 45 min; unseenthrottle has its own part c repro |
| `bp-rel-feat-*` (12) | features shipped on and new/changed get part c with their forced repro (fix on, counters) instead; features shipped off are not in the release (smoke and soak run their off path) |
| `sv-rel-rare-route-bits`, `bp-rel-rare-big-crowd` come back via `@crowd`; `sv-rel-rare-winter-pond`, `sv-rel-rare-death-walk`, `sv-rel-rare-horse-ride`, `fr-rel-rare-world-walk` | second world of a rare route mode that runs in its first world; a feature with a world-specific risk adds `@route-all-worlds` |
| SV/IP matrices and 5 trips (only when no save-path feature changed; for v0.1.5 they run) | save code unchanged: its matrices passed in the previous release; the BP matrix and the france trip run every release |

**Gaps that remain:** (1) save size after long play: the soak does not save (TODO behind session reuse: save at the soak's end in the same load); the matrix saves give size after short play only. (2) IP/SV get 6 min of play instead of 12 + rare jobs. (3) Interactions of a new feature with an unchanged feature's rare route mode are covered only by the bundle repros and the soak, not by that mode's rare job. (4) Features with no forced repro (list above) are checked only through smoke, soak and the bundle. Their counters are not required to rise in this queue; `v015-allon-check.ts` over the soak's dumps can check them.

### Multi-repro per load and session reuse

Not on master yet (other agents work on `queue.ts`/`profile-world.ts`). The generator emits plain one-load jobs, so the queue runs today. A TODO in `release-check.ts` marks where grouping by save goes: part e is already sorted by save. Each grouped job saves ~1.7 min of load and profiler start, ~45 min over the 26 rare jobs. The soak's final save goes in the same load.

### Checks [verified]

`node tools/release-check.ts --self-check`: on-key matching (missing key = off), change attribution (paths, shared-line regex, test files ignored), derivation of hand-written ABBA and `loop`-format repros in both modes (target on, other shipped switches on, unshipped switches off, unknown switch warned, missing bundle switches added as an arm step, `checkLoop` valid), a whole build on fixtures, the measured estimate, the coverage rows, the text splice of `repros.json` (CRLF kept, rerun replaces, empty removes), and every map id, repro id and rare id against the real files. Also in CI (`build.yml` self-checks). `queue.ts tools/harness/queues/release-check.json --dry-run` on a scratch copy with the 6 derived repros installed: 41 jobs, 6 stop rules, exit 0. The only remark is the missing release asi `game-copy/ts3native.asi.rel020`, which is not built yet. Not checked: any game run (I-170-1..3, ledger §274).
