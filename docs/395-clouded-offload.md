# 395. Clouded offload: clouding file work off the sim thread

Status: built 2026-12-09 (`feature/clouded-offload-1209`, ts3native 0.36.324-coff1209, ic version 10), not run. Default OFF
(`[Clouded] Offload=0`). Ledger docs/51 §738-740. Correctness queue `tools/harness/queues/clouded-offload-1209.json` (not chained).

Goal (Rodney 12-09, PLAN Goal, docs/23 #17): move every piece of clouding work that can safely leave the sim thread to another
core. Judged by counts (calls / bytes per page-in that the sim thread no longer does), never by timing runs (12-08 rule).

## 1. Safety map

Rule for every candidate: nothing off the sim thread may call EA engine code or touch a managed game object. EA's Boehm GC has no
allocation lock and scans only the collecting thread's stack [verified docs/120 §1.1], so any managed work off thread is unsafe.

| # | Candidate | Off thread? | Inputs that need a snapshot | Thread risks | Basis |
|---|---|---|---|---|---|
| 1 | Census / id compares (ClassCensus, IdDiff, ObjDiff, IdentityDiff, CiCompare) | NO | - | managed objects, managed allocation; they feed synchronous page-in / re-cloud decisions | [verified] docs/120 §1.1; source read |
| 2a | Manifest / ledger / defer list / census dump / RecSkip index / pick writes: the disk flush | YES (built) | the bytes are already in the file; verify copies them | a rewrite of the same path while the flush holds it (MoveFileEx REPLACE fails): `CoBeforeRewrite` drains first | [verified] pure Win32 in ClWriteAll |
| 2b | Same writes: formatting the rows | NO | - | reads EA memory (`ClLotObjects`) | [verified] clouded.cpp |
| 2c | Save-load `.nhd` snapshot copy (`ClSnapTake`) | YES (built) | source size + mtime pin (taken on the sim thread) | the save rewrites the .nhd: `ClSavePre` drains; deferred page-in reads the copy: drains while a copy runs | [verified] file-only |
| 2d | Manifest check at page-in (`ClPageCheck`: header, CRC of the page) | YES (built) | gen, guid, world hash, link stamp; both files' size + mtime before and after the read | page rewritten after the check: stat mismatch = miss, the sim thread checks as before; same lot posted twice: one pending per lot | [verified] pages are written once per generation (new gen = new name) |
| 2e | Page prune (`ClPrunePages`) | YES (built) | the live rows (copied into the job) | a page-out's next generation picks names from the folder: `ClOutBeginImpl` drains a pending prune first | [verified] ClPruneRun reads only the folder + rows |
| 2f | Page-out rename + header | flush only | - | the rename / header result decides the page-out (failure = data loss), so they stay synchronous with unchanged error semantics | [verified] |
| 3 | Prefetch of the next lot's package resources (travel window) | OS file cache only (built) | the paged row (id, gen) | EA's `GetResource` (0x4B0480) holds the global lock 0xFB2CD0 over ReadFile, decompress and factory, no mmap [verified docs/08 §2.2]: calling EA streaming off thread is out. Reading our page file on the worker (the check, 2d) warms the OS cache for EA's own later read. | [verified] docs/08; gain [inferred] I-740-1 |
| 4 | Catch-up prep (CxRun, CxRecloud, alarm carry, season replay) | NO | - | managed (alarms, Sims, seasons) | [verified] docs/120 |
| 5a | Holder checks, preload ring scans, far-Sim distance scans | NO | - | managed objects | [verified] |
| 5b | `ClNextGenIn` folder scan (page-out) | stays | - | runs once per page-out, its answer is needed right away; a drained prune keeps it exact | decision |
| 5c | CRC32 bit loop | stays, now table driven | - | exact same values (selftest: table = bit loop, 0xCBF43926) | [verified] selftest |

## 2. Design (native/ts3native/clouded-offload.inl)

- One FIFO worker thread (`CoMain`, 256 KB reserved stack), the SaveWrite FlushMain pattern. Jobs: `CO_FLUSH`, `CO_SNAP`, `CO_PRUNE`,
  `CO_CHECK`. The worker touches only Win32 file APIs, its own job struct and the CRC table. Every job is run under `__try`; a fault
  marks the job (ok = -99), counts it, and the sim-thread path runs for it.
- Hand-off: the queue and the done list are under one critical section; everything else (verdict cache, pending lists, stats,
  `g_clSnap`) is changed only on the sim thread when `CoPoll` / `CoDrain` applies done jobs. `g_coSnapLeft` / `g_coPruneLeft` are
  interlocked counters the drain points read.
- Drain points (sim thread waits for the worker, logs only waits > 50 ms, 120 s ceiling then `cloudoff: drain timeout`): world open,
  world quit (`CoQuit` then clears the verdict cache), native save, page-out with a prune pending, deferred page-in with a snapshot
  copy pending, paged page-in whose page has a flush or a check pending (EA's share mode for the page open is not known
  [inferred I-738-1], so no worker handle meets it), a rewrite of a path whose flush is pending, a snapshot drop with a copy pending,
  flush lists full (CL_MAX).
- Share modes: worker opens share read, write and delete; with the worker running `ClReadAll` shares write + delete too.
- Exit: a job cut by ExitProcess loses nothing (a flush is in the OS cache, prune orphans go at the next save, a check is a cache,
  the snapshot is removed at quit). The ledger write stays synchronous.
- Durability: without `MOVEFILE_WRITE_THROUGH` and with the flush later, only a power loss in that window can lose a write
  [inferred I-739-1].
- Check reuse (`CoCheckTake`): the page-in uses the worker's verdict only for the exact inputs (gen, guid, world, stamp) and when
  both files' size and mtime equal the ones the worker read before and after; anything else is a miss and the sim thread reads
  and checks as before. Verify runs both and compares the verdict strings.
- Prefetch: icall `CloudedNative.Prefetch(lo, hi)` (ic version 10; stub -1): posts a check of a paged, not save-load-deferred
  row. ts3fixes' preload scan (`PlScan`) calls it for every candidate lot before its capped loop; -1 latches it off for the session.

## 3. Switches (ts3native.ini [Clouded], all default 0 / off)

| Key | Default | Meaning |
|---|---|---|
| `Offload` | 0 | worker on |
| `OffloadFlush` / `OffloadSnap` / `OffloadPrune` / `OffloadCheck` / `OffloadPrefetch` | 1 under Offload=1 | single parts |
| `OffloadVerify` | 0 | diagnostic: compute every result the sim-thread way too, log `cloudoff verify ok|diff` |

Read-back: `OK   clouded: offload Offload=1 flush=1 snap=1 prune=1 check=1 prefetch=1 verify=1: one worker thread (docs/395)`
(`SKIP ...: worker thread not created` when CreateThread fails; then everything runs on the sim thread).

Household rule: not applicable (file I/O of the clouding store, no Sim state). Results equal the sim-thread path by construction
(same functions) and by verify.

## 4. Counts (the metric)

`cloudoff summary <when> flushes= fail= snaps= fail= snap-bytes= prunes= pruned= checks= stale= check-bytes= hits= misses= prefetch=
worker-us= waits= wait-us= verify ok= diff= skip= faults=` at the first 8 page-ins then every 16th, at each save and at world quit.
Off the sim thread per page-out: 1 FlushFileBuffers per written file (page, header, manifest, defer list) and the prune scan; per
page-in with a hit: the header + page read and CRC (`check-bytes`); per save load: the whole .nhd copy (`snap-bytes`).

## 5. Tests

- `native/ts3native/clouded-offload-test.h` (`selftest.exe --clouded`): CRC table = bit loop; each job kind off thread = on thread
  (flush verify equal / differs / skipped, empty write, missing file; snapshot pin cases, copy failure, CRC verify; check verdict
  per input, huge page > 16 MB, empty page; prune run = dry run, live rows kept, broken manifest keeps all); real worker FIFO order,
  40 rewrites of one path in flight, check dedupe, prefetch counter, concurrent page-in right after its prefetch (held, then a hit),
  new generation never served an old verdict, flush of a file removed before the worker ran (page-out abort), snapshot take /
  drop while copying, world quit and save with work in flight (all drained, caches empty), list limits (CL_MAX), worker fault
  caught, ini read-back of every key, the Prefetch icall's answers, log cadence.
- Coverage (clang `-fprofile-instr-generate`, `selftest --clouded`, 2026-12-09): see §6. Mutation: `tools/mutate-clouding-native.ts
  --only clouded-offload` (§6).

## 6. Quality before the first live run

Coverage, mutation and the first-run readiness list. Queue preflight (`queue.ts --dry-run`): ok; one WARN (the check verify regex matches the word `good` through a %s value, intended); forbidden-switch check (logForbid `settings on: kX` vs the pinned tuning): 0 on.

### 6.1 Coverage

clang-cl `-fprofile-instr-generate -fcoverage-mapping` build of `selftest.cpp`, `selftest-cov.exe --clouded`, llvm-cov export
(VS 2022 bundled LLVM; no install needed). Mutation (§6.2) ran on the code before the §6.5 per-kind cadence change:

| Unit | Lines | Branch sides | Functions |
|---|---|---|---|
| `clouded-offload.inl` | 309/315 (98.1%) | 292/350 (83.4%) | 33/33 |
| changed `clouded.cpp` functions (ClWriteAll, ClPruneRun, ClPrunePages, ClSnapTake, ClSnapApply, ClSnapDrop, ClIcPrefetch, ClCrc32, CoNameHash) | - | 94/128 (73%, most of the misses are pre-existing ClSnapTake / ClWriteAll I/O failure branches) | 8/9 (ClPrunePages: the 2-line sync/offload switch, both callees covered) |

Lines not covered: the out-of-memory flush fallback in `CoPostFlush` (4 lines, `calloc` failure) and `CoRunGuarded`'s `__except` body (2 lines): clang's counters do not count SEH handler entry; the MSVC selftest
asserts the path (`CoRunGuarded == 1`, `ok == -99`, `faults == 1`). The 57 branch sides not taken, by class (counts approximate, read off the llvm-cov branch list): allocation failure
(`CoNew` / `malloc` NULL: 9), Win32 failure that cannot be made on demand (`CreateEvent` / `CreateThread` / `ReadFile` /
`FlushFileBuffers` mid-call: 10), a file changed by another process between the worker's before and after stat (the stale
verdict path, 12: the stale result is a miss, the sync path runs), log caps past 8 / 16 / 64 lines (6), the 120 s drain timeout and
a drain wait over 50 ms (2), and `&&`-chain short-circuit sides whose earlier condition always decides (18).

### 6.2 Mutation

`node tools/mutate-clouding-native.ts --tree <worktree> --only clouded-offload --n 24` (seed 777, `selftest.exe --clouded`):
first pass 16/24 killed; the 5 log-only survivors (drain timeout test, page-in summary cadence, flush-fail cap, verify line
cadence) and the check-off short circuit were then killed by a log tap in the selftest (`TcoTap` counts the lines) and a
check-off test: second pass **21/24 killed**. The 3 survivors are equivalent or unreachable in a test:

| Line | Mutant | Why it survives |
|---|---|---|
| `CoRunCheck`: `DWORD hn = 0, pn = 0;` | off-by-one initial value | out parameters, always written by `ClReadAll` before use (equivalent) |
| `CoPostCheckAt`: `if (!j) return false;` | return value | `CoNew` returns NULL only when `calloc` fails (not forced in a test) |
| `CoStart`: `g_coWake && g_coIdle ? CreateThread(...)` | `&&` to `\|\|` | both events are created together; only a `CreateEventW` failure tells them apart |

### 6.3 First-run readiness (pre-mortem)

| Way the first run could fail | Closed by |
|---|---|
| Rename over a file the worker flushes (MoveFileEx REPLACE fails, a write lost) | `CoBeforeRewrite` drains for that path; selftest 40 rewrites in flight |
| EA opens a page while the worker holds it (share conflict, page-in fails) | paged page-in drains a pending flush / check of that lot (`CoPageReady`); worker opens share all |
| Deadlock with PkgLock or EA locks | the worker takes no EA lock and calls no EA code; its only lock is its own CS, never held across I/O or a wait; drains wait on the idle event with no lock held |
| Drain hang | 120 s ceiling, `cloudoff: drain timeout` in logForbid |
| Stale verdict served | exact inputs + before/after stat of both files; new gen = new file name; selftest |
| Snapshot of a .nhd the save rewrites | `ClSavePre` drains; pin by size + mtime |
| Prune racing a page-out's new generation | `ClOutBeginImpl` drains a pending prune |
| Worker fault | `__try`, sim-thread path runs, `cloudoff: worker fault` in logForbid |
| Missing read-back / wrong build | queue logRequire: version `0.36.324-coff1209`, the `OK   clouded: offload ...` line, `cloudoff verify ok kind=write`, summary with flushes > 0 |
| Hollow repro (offload never exercised) | logRequire per job: check hits + prefetch > 0 (preload ring), snapshot `(worker)` + snaps > 0 (save load) |
| Wrong package pin | fixes packages built with the 1208o variant tunings (0 tuning keys differ), registered; queue.ts preflight incl. the forbidden-switch check |
| Regex mismatch on real lines | regexCases built from the exact format strings (selftest `CoSummary` / `CoVerLine` lines) |
| Save change | none: no mod data in saves; the store files are the same bytes as before |

### 6.4 Thread-safety audit (every function the worker reaches) [verified, source read 2026-12-09]

| Function | Touches | Verdict |
|---|---|---|
| `CoMain`, `CoRunGuarded`, `CoRun` | queue / done list under `g_coCs` (never held across I/O), `g_coWake` / `g_coIdle`, interlocked `g_coSnapLeft` / `g_coPruneLeft`, `g_coVerify` (set before `CoStart`, read only) | safe |
| `CoRunFlush`, `CoRunSnap`, `CoRunCheck`, `CoCrcFile`, `CoCrcStep` | the job struct (owned by the worker until it is on the done list), Win32 file calls, const CRC table | safe |
| `ClReadAll`, `ClStat`, `ClPageCheck`, `ClCrc32`, `ClPruneRun`, `ClParse`, `ClParseList`, `ClNameTicks`, `ClPageName` | locals and arguments only (`ClPruneRun`'s `src` buffer made local for this); `ClReadAll` reads `g_coThread` (set once) | safe |
| `ClUs` | lazy static frequency: first read forced on the sim thread in `CoStart` (and idempotent anyway) | safe |
| `Log` | one `WriteFile` per line; `g_logTap` (AdaptDiag) takes its own critical section; other ts3native worker threads log the same way | safe |
| `malloc` / `free` | static CRT heap (/MT, thread safe); never the Mono / Boehm heap | safe |
| EA engine, Mono, managed objects | none reached (no `Readable` / `CL_RD` / mono_* in any worker function) | - |

### 6.5 Rule review findings (ts3-rule-reviewer, 2026-12-09) and what was done

| Finding | Done |
|---|---|
| MAJOR: the verify-line cadence was shared by all kinds, so many `kind=write` lines could hide the first `kind=snap` / `kind=check` line the queue requires | cadence now per kind (`g_coVerK`); selftest: a snap line is logged while write is past its first 8 |
| version regex unescaped dots, regexCase not the real line format | `^ts3native 0\.36\.324-coff1209 `, cases from the real `ts3native <ver> <date> <time>` line, the 1208o version case dropped |
| no memory for a flush job: the flush was dropped | flushes on the sim thread then (as before the offload) |
| a second snapshot request while a copy runs returns silently | intended: one copy at a time, the running copy sets the snapshot |
| after the 120 s drain ceiling the step goes on while the worker may still hold a file | kept: a hang is worse; the timeout line is in logForbid, so such a run FAILs and is triaged |
