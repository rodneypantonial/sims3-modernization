# 170. Faster tests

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
