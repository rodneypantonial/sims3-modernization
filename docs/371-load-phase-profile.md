# 371. Load phase profile: `[LoadProfile]` and the load speedup candidates

2026-12-04, branch `feature/load-profile-1204`. Built + native selftest; queue `load-profile-1204` written and dry-run, NOT RUN. Rodney: "we do load measurements too". Every load speedup also helps Boundless Atlas, which loads window lots on each slide. Ledger §662. Builds on `[LoadProf]` (docs/39 §10, the world-load routing share).

## 1. What it logs

`[LoadProfile] On=1` (ts3native.ini, default 0) turns on the `[LoadProf]` sites and seven more (§2), and writes a timeline of marks. Each mark holds the QPC wall time and the CPU time (kernel + user, `GetThreadTimes`) of the main thread and of the sim thread (the thread that runs `LoadWorld`; "-" before the first load). One log line per pair of marks next to each other:

`loadphase <block> <i>: <from> -> <to>: wall <ms> ms, main <ms|-> ms, sim <ms|-> ms`

Blocks:
- `startup`: process created (`GetProcessTimes`) -> ts3native init -> load states (`LoadState_CreateState` id) -> DxDiag enter / leave -> Mono init enter / leave -> first `LoadWorld` entry. Then the startup site rows (Mono init, assembly image opens, DxDiag, load states: calls, ms, max) and `loadphase startup total`.
- `load N`: `LoadWorld` entry -> `World_LotStreaming` (main) -> `CreateLotsFromLayer` -> `LoadLots` -> `World_PostLoadInit` (main) -> `LoadWorld` leave -> `EndLoadObjects` -> world event 7. Then `lots: <n> lots, <ms> in Lot_Load, max`, `lot top 1..10` (sequence number and Lot object pointer), the `EndLoadObjects` row, `window: LoadWorld entry -> event 7`.
- `load N first frame`: event 7 -> the first `Frame_RenderAndPresent` call after it, and LoadWorld entry -> that frame; for load 1 also `process created -> first frame`.
- `between N`: event 7 of load N -> the next `LoadWorld` entry (play, menu, the reload's managed setup).

The `[LoadProf]` lines (`loadprof window`, routing and phase rows) still come at event 7. Process start to the main menu has no own mark yet: the menu is managed UI inside the gameplay load state [inferred]; queue.ts `row.loadSplit` (launch -> menu, menu -> live) gives it beside the timeline.

Not built (next lane, §4): per-handler time of the managed `OnWorldLoadFinished` / `PostLoad` handlers (top 10), and a mark for Sim instantiation. Both need managed hooks (ts3fixes); today the window minus `LoadWorld` is the managed post-load time as a whole, and `[Diag] ModTime` (docs/298) samples its methods in its load block.

Observe only: each stub times the call and runs the game's code with the same registers, flags and stack; no Sim, save or setting changes. Counters v230 `lpf*` (32 int32 at 0x6BD8, docs/registry.md). Costs: one stub per frame on the main thread (no timing, a flag read), two `GetThreadTimes` per mark (about 25 marks a load). No leak: 64 static marks, the sim thread handle is swapped (old one closed) only when `LoadWorld` runs on another thread; blocks reset at every `LoadWorld` entry.

## 2. Hook sites (Steam 1.67)

All [verified] 2026-12-04 on the Steam 1.67 exe (sha256 10b2423e...) with capstone and a raw rel32 scan of `.text`: the stolen bytes are whole instructions with no relative operand, no rel32 call or branch lands inside them, each call site is `E8` to the named target, the slot holds the target. REA (Ghidra) did not answer within its tool timeout this session, so REA was not the checker. `steerro-test` re-checks every row on the image.

| Site | Kind | Address | Notes |
|---|---|---|---|
| `Lot_Load` (per lot) | entry, 6 bytes `55 8B EC 83 E4 F0` | `0xACF520` | one direct `E8` caller, rest indirect; `ecx` taken as the lot [inferred: thiscall] |
| `ScriptHost_EndLoadObjects` | entry, 5 bytes `83 EC 20 8B 01` | `0x769470` | no direct caller (host slot `+0xF8`, docs/38) |
| `MonoScriptHost_Init` | vtable slot | `0x108B6A0` -> `0xD7E560` | the body may carry another tool's MinHook detour (docs p5 table), so the slot is swapped, never the prologue |
| `mono_image_open_full` | entry, 5 bytes `53 8B 5C 24 08` | `0xE84140` | 3 callers; counts assembly image opens [inferred: role from docs/119] |
| `VRAM_DxDiag` call | call site | `0x613EA6` -> `0x612640` | skipped when `[Startup] DxDiagCache` owns the site |
| `LoadState_CreateState` call | call site | `0xEC6C52` -> `0xEC6A80` | first stack argument = state id bit (1..0x40, the range check at `0xEC6A87`) |
| `Frame_RenderAndPresent` call in `MainLoop` | call site | `0xECAAFC` -> `0xEC9F00` | first frame after event 7 [inferred: = loading screen gone; the screen is managed UI] |

Other builds: retail 1.67 rows in `ts3addr-retail167.h` [inferred: masked 20-byte pattern match near the neighbouring rows, call targets cross-checked against the table; `0xECAAFC` -> `0xECB2FC` by its call to the mapped `Frame_RenderAndPresent`]. EA 1.69: all nine rows are 0 (unresolved; the EA dump in game-copy did not pattern-match even known rows), so on EA the new sites are skipped and logged and the timeline is partial. `[LoadProfile]` is not on the EA ini allowlist. Gap to close with `tools/port-run.ts` on a decrypted EA exe.

A site whose bytes differ (another section owns it) is skipped and logged (`SKIP loadprof ...`); the header line reads `OK  load phase profile: 35 of 35 sites hooked` or `PART ...`.

## 3. Queue `tools/harness/queues/load-profile-1204.json`

Correctness + measurement, NOT RUN, dry-run clean (preflight ok, 6 jobs OK). Build `ts3native.asi.lpf1204` (0.36.312-lpf1204, sha256 8fcd23e1...), ini `ts3native.ini.lpf1204` (m1203n ini + `[LoadProfile]`), ts3fixes / ts3agent m1203n, Bin state apex. Pairs (first = colder cache, second = warm; the standby list is not purged, so "cold" is not a cold boot):
- Sunset Valley new game from the menu (`run.profile.loadWorld`, 2 min window);
- Sunset Valley save + one menu-route reload + one direct reload (`save-reload.ts`), loads 2 and 3 are the reloads;
- big save with the many-mods script set + synthetic CC (Baseline-IP + `many-mods-s` + `many-mods-cc`, the load-split fixture of 2026-11-20). PREP: `game-copy/cc-synth/many-mods-cc` is missing in the checkout; rebuild it with `tools/cc-gen.ts` or these two jobs refuse.

Every job requires the version and phase lines (regexes with test cases in the queue), `scriptErrorsMax: 0`, forbids `marks dropped`. The timing minutes are 4, so queue.ts adds no auto-smoke; the first job acts as the smoke (`stopQueueOnFail`). Timing use needs a quiet machine.

## 4. Load hot path and speedup candidates (hypotheses, to be ranked again by the profile)

What is measured already (docs/39 §10.1, 2026-10-19, `[LoadProf]`, BP / IP / SV): harness load 24-26 s, `LoadWorld` entry -> event 7 15.8-17.5 s, routing 4.0-4.7% of the load, of which the water grid build ~0.9-1.1 s. Event 7 waits for the script host's pending tasks (docs/94 §9.1), so the window ends after the managed post-load work. Many-mods tester: load iteration 284 s (docs/302).

| Rank | Phase | Candidate | Source | Gain [inferred unless noted] | Risk |
|---|---|---|---|---|---|
| 1 | startup | DxDiag VRAM answer from the sidecar (`[Startup] DxDiagCache`, built, default 0) | docs/284 | up to ~60 s on affected machines, 0 elsewhere; COM worker busy ~5 min after | low (same answer replayed) |
| 2 | startup / load | EA script tuning cache `scriptCache.package` never fills on the first start after a delete | docs/581 | the managed tuning parse of every start until it fills | low |
| 3 | load (managed) | managed post-load (window minus `LoadWorld`, ~5-8 s on BP-like saves): handler cost, Sim instantiation (11-22 ms p50 per Sim + deferred OnStartup, docs/325), script speed (JIT, docs/537) | docs/325, 537, 302 | seconds on big saves; per-handler numbers are the next lane (§1) | medium (script order must stay) |
| 4 | load, many mods | script mod assemblies and package index grow with the mod count (L1-L9) | docs/302 | large for mod-heavy players (284 s iteration), small on vanilla | medium; CC lookups mostly Apex-covered |
| 5 | load | water grid G build ~1 s per load on the sim thread: cache per world or build on another core | docs/39 §10.1 [measured], docs/100 §13 | ~1 s per load, more on water worlds | medium (cache key = terrain + water) |
| 6 | load (Atlas) | born-paged progressive lot load (clouded lots load later) | clouded-load lane (Modernization; the brief's "docs/370" is another topic, number not found) | the far lots' share of `Lot_Load` (top-10 list will show it) | medium-high (holder checklist) |
| 7 | load | `Lot_Load` is serial on the sim thread: prefetch the next lots' resources on a worker while one lot builds (new) | this doc | depends on the cold-vs-warm gap: large gap = I/O bound = prefetch helps | medium |
| 8 | first frame | load stages floors / roofs / walls first, camera stream priority | docs/278 | first-frame time after event 7, likely small | low |
| 9 | load | loading screen renders only every 100 stopwatch units (~10 fps, docs/538 §3) (new) | docs/538 | nothing to gain: it already yields to the load | none |
| - | load | terrain optimizer copy | docs/360 | none at load: the copy is not built at world load [verified there] | - |

Decision rule: rank again from the `loadphase` lines of the queue. A phase that is the same cold and warm is CPU-bound (code speed, off-thread work); a cold-warm gap is I/O (prefetch, cache, fewer files). Work only on a phase above ~10% of the load (the docs/39 rule).

## 5. Effort

Build, selftest, queue and doc: done (~3 h agent time). Queue: ~3 h of game time (6 jobs). Next lane (managed handler top 10 + Sim instantiation mark in ts3fixes): ~1-2 h build + one correctness job.

## 6. Collector and report (2026-12-04, opt-in)

Rodney's cut: `[LoadProfile]` stays default OFF everywhere (no queue.ts default-on, no timing-job rule, no hook-cost measurement; the stub is one flag read per frame plus the load-time marks, see §1). A job opts in with `"loadProfile": true` (queue.ts writes `[LoadProfile] On=1` into the job ini; a job `ini` key of its own wins; `ourMods: false` jobs never get it) or sets the ini key itself.
- `tools/harness/load-profile-collect.ts`: after each job queue.ts parses the `loadphase` lines of the job's ts3native.log copy and appends one row per load to `probe-out/load-profile/loads.jsonl` (git-ignored). No loadphase line (switch off, build older than lpf1204, EA 1.69 with unresolved sites) = no row and no warning. Row tags: queue, job, build (native asi sha12 / ts3fixes sha8 / Atlas sha12 when the row has them), apex asi label, world (save name or `new game`), kind (`new game`, `save`, `reload`; `slide` comes from the queue.ts job key `"loadKind": "slide"`, which needs `"loadProfile": true` and tags every load row of that job), modSet (modSet or ccSet), ccCount, temp (`cold` = load 1 of a fresh game start, `warm` = later loads and reused / rewound sessions), machine (the row's noise verdict), plus windowMs, firstFrameMs, lots, lotMs, startupMs and `phases` (`from -> to` wall ms, repeated pairs add up).
- `node tools/harness/load-profile-report.ts --loads [loads.jsonl]`: per group (world + modset + cold/warm) and build, median and p90 per phase. `--loads <file> --compare <buildA> <buildB>` compares two builds only inside a group both have; other groups are listed as not comparable (exit 1 when nothing was comparable). Only a report run puts a summary in `docs/data/`; the raw rows stay in probe-out.
- Tests: `node tools/harness/load-profile-collect.ts --self-check` (fixture parsing, regex cases, tags, no-row case), `load-profile-report.ts --self-check` (grouping, comparison rule), `queue.ts --self-check` (default has no key, opt-in, opt-out, job ini wins, bad value refused). Mutations checked: default-on injection, dropped `from ->` in the phase key, dropped modset from the group key; each made one self-check fail.
- Data appears only for a native build that contains `loadprof.cpp` (`ts3native.asi.lpf1204`, 0.36.312-lpf1204) or the next combined native build that merges this branch; every queue pinned to m1203n or older logs no phases. To collect: repin the queue to that build, set `"loadProfile": true` on the jobs.

## 7. Routing phase lines (2026-12-04, branch `feature/lpf-routing-phase-1204`, docs/373)

Build `ts3native.asi.lpfrt1204` (0.36.312-lpfrt1204), same ini as lpf1204, no new keys or sites. With `[LoadProfile] On=1`:
- one line per lot floor update (`Lot_FinishLoad` call `0xACF3CF` -> `0x834DC0`, lot files older than `0x45`), inside the load window: `loadroute floor <n>: lot 0x<8 hex> version 0x<hex>, <ms>.<3> ms` (version = `lot+0x78`, `?` if unreadable);
- one line per load at world event 7, before the `loadphase load N` block: `loadroute load <N>: R <ms>.<3> ms, water grid <ms>.<3> ms (<k> builds), floor update <c> calls <ms>.<3> ms max <ms>.<3> ms, postload tail <ms> ms`. When `[RouteSnap]` owns the three water grid call sites the water part reads `water grid skipped (sites owned by another section)`; the postload tail (`World_PostLoadInit` leave -> `LoadWorld` leave, the span that holds the load-time water grid build [inferred, docs/373 §2]) is then the stand-in. `-1` = a mark is missing.
Native selftest `TestLoadProfile` covers the frame arg, both line formats, the skipped and timed water cases and the tail.

## 8. Phases 2 (2026-12-04, branch `feature/lpf-phases2-1204`)

Built + native selftest, no game run (the combined `world-census-1204` queue on `feature/street-cloud-1204` merges this branch and measures it). Part of `[LoadProfile] On=1` (no new switch, default 0). Counters v232 `lpf2*` (docs/registry.md). Build `ts3native.asi.lpf-phases2-1204` (0.36.313-lpf2). Ledger §665. Why: SV new game, `LoadLots` enter -> `EndLoadObjects` 17.6 s, of which `Lot_Load` 10.6 s (92 lots); ~7 s unattributed; post-load to event 7 3.9-4.3 s.

The 14 new sites are timed only inside a load window (LoadWorld entry -> event 7); outside it the stub returns at once (a flag read). Each row has a load part (before the `EndLoadObjects` leave) and a post part (after it, to event 7). Times are inclusive.

| Phase | Site | Kind | Steam 1.67 | Status |
|---|---|---|---|---|
| 1 script | `BindLoadedObject` (managed `ScriptCore.LoadSaveManager`) | MonoScriptHost vtable slot +0xF0 | `0x108B780` -> `0xD74390` | slot [verified]; managed name [verified]: `MonoScriptHost_Init` looks it up into the host field the slot body reads; use at load [inferred] |
| 1 script | `LoadObjectStack` (same class) | slot +0x104 | `0x108B794` -> `0xD74540` | same |
| 1 script | script proxy create (`Simulator.RefObj`, `ITask.set_ObjectId`, `ScriptProxy.get_Target`) | slot +0x19C | `0x108B82C` -> `0xD77920` | slot [verified]; role [inferred] from the three methods it calls |
| 1 LoadLots | `Lot_Load` split by caller | return address of the existing `Lot_Load` frame | lot loop `call edx` `0xC67D0F` (lots at manager+0x9C), world lot `0xC67E14` (manager+0xB0, after the loop) | calls [verified]; manager+0xB0 = lot 0 [inferred] |
| 1 LoadLots | 8 direct calls in `WorldManager_LoadLots` | E8 call sites | `0xC67917`, `0xC67951`, `0xC679B7`, `0xC67A16` (setup), `0xC67A67` -> `0xAAA360` (first pass per lot), `0xC67CFC` -> `0xAA9050` (lot state 2 path instead of `Lot_Load`), `0xC67D36` -> `0x8621C0`, `0xC67D82` -> `0xC65A20` (failed lots) | sites [verified]; roles [inferred] from the loop shape |
| 2 mint | IL -> mint transform `0xE643B0` | client of the one transform detour (ilpatch.cpp `g_ilpTimed`; [IlPatch] HeaderGuard installs it in every configuration) | n/a | [verified] owner chain; no own patch |
| 3 Sim | `CacheOutfit` | entry, 5 bytes `53 56 57 6A 00` | `0x5E2A00` (callers: icall `CASUtils.SimBuilderCacheOutfit` `0x5A5D40`, `0x9CDDF0`) | [verified] bytes + callers; role from docs/539 |
| 3 Sim | part compositor | entry, 5 bytes `83 EC 10 53 55` | `0x5E2C10` | bytes [verified]; role from docs/539 [inferred] |
| 4 post | per-object script startup (`ScriptProxy.CreateLogic` / `PostLoad`) | entry, 6 bytes `55 8B EC 83 E4 F8` | `0xD7FE80` (called from `MonoScriptHost_Simulate` `0xD81D14`, `0xD81EFD`) | bytes + callers [verified]; role [inferred] from the two methods |

Checks: capstone + raw rel8/rel32 scan of `.text` on the Steam 1.67 exe (sha256 10b2423e...): whole instructions, no relative operand, no branch into the stolen bytes, call sites E8 to their target, slots hold their target. No other ts3native section uses these addresses (grep); [LoadProfile] installs before [IlPatch] and skips any site whose bytes differ (`SKIP loadprof ...`), as in §2. Retail 1.67 and EA 1.69: the 27 new rows are 0 (unresolved), so the sites are skipped and logged there.

Not built: (a) Sim instantiation as one number: `Simulator.CreateObject` is an icall whose first instruction is a relative call, and its host slot (+0x17C) is a getter, so there is no clean native site; the outfit rows count the Sim-specific native work, the proxy row counts every scripted object. A managed mark in ts3fixes (docs/325) is the way to a per-Sim number. (b) Household vs non-household split of the post-load work: not cheap natively. (c) Per-handler `OnWorldLoadFinished` times: managed.

Log lines (at event 7, after the `EndLoadObjects` row; parsed by `load-profile-collect.ts` into `phases` keys `site2 <name> load|post[ calls]`, `loadlots: <part>`, `mint: load|post ms|transforms`):
- `OK   load phase profile 2: <n> of 14 sites hooked (<s> skipped), mint transform timing on|OFF (...)` (once, at the first LoadWorld entry)
- `loadphase <block> site2 <name>: load <n> calls, <ms> ms, max <ms.us> ms; post <n> calls, <ms> ms, max <ms.us> ms`
- `loadphase <block> loadlots split: LoadLots <ms> ms = lot loop <ms> ms (<n>) + world lot <ms> ms (<n>) + other Lot_Load <ms> ms (<n>) + script outside lots <ms> ms + rest <ms> ms; script inside lots <ms> ms` (rest can be negative when the parts nest)
- `loadphase <block> mint: load <n> transforms, <ms> ms, max <ms.us> ms; post <n> transforms, <ms> ms, max <ms.us> ms`
- `loadphase <block> mint top <1..10>: <ms.us> ms <Namespace.Class.Method>`
- `loadphase startup|between <n> mint outside: <n> transforms, <ms> ms, max <ms.us> ms`

Reading it: `mint: load` + `post` ms is the most a persistent transform cache could save at load (it still pays the cache read). Script outside + inside lots against `LoadLots` answers how much of the 7 s is script binding.

Tests: `TestLoadProfile2` (native selftest: window gate, LoadLots split, script inside/outside lots with a nested script frame, mint parts + top 10, outfit row, post-load rows, every line format via the log tap); `load-profile-collect.ts --self-check` (fixture lines + regex cases). Report: `load-profile-report.ts` groups every `phases` key, so the new keys need no change there.
