# 270. Snapshot / rewind for faster, identical-start test games

2026-11-15. Design input: Dalexlol's rewind notes of 2026-11-14 (GitHub alexvixell35-stack, "Faster, steadier tests: snapshot /
rewind instead of reloading"). The idea, the option list, the phase timings and the rewind design sketch are his; this doc adds
the read-only churn census (§3), the decision (§4) and the fallback (§6). Test-only, never for players.

Status: census tool built and run on one DXVK job [verified]. Bridge-arm census queued, not run. Rewind tool built and guarded
(§8), every guard proven on a toy process with its success and its refuse path [verified]; nothing of it has run on the game
yet (smoke queue §10, not run). No game was started by this lane.

## 1. Why

- A world load is ~12% of a 12-min test job (median 27 s load, 29 s launch, 8 s menu settle, ~15 s close + swap)
  [community-reported: Dalexlol's harness timestamps, 131 games]. An instant load saves at most ~1.5 min per job.
- The bigger win is an identical start state for every A/B game: Isla Paradiso in-load CV is 0.23 [community-reported, same source].

## 2. Options (from the notes)

1. Full process checkpoint/restore on Windows: no tool exists (CRIU, DMTCP are Linux only; libTAS needs software rendering and
   restores only within one process lifetime) [community-reported].
2. VM with a virtual GPU (VMware Workstation): snapshots work with 3D acceleration; no Vulkan in the guest, so no DXVK, bridge
   or Apex: screening only [community-reported].
3. In-process rewind: restore memory and thread contexts inside the same running process, so threads and handles stay alive.
   Feasible only where TS3W holds no GPU device of its own, i.e. under the RTX Remix bridge [inferred, Dalexlol].

## 3. Feasibility census (the notes' step 1)

Tool: `node tools/harness/rewind-census.ts snap|diff|watch|--self-check` (+ `tools/harness/rewind/RewindCensus.cs`, Add-Type in
64-bit PowerShell). Read-only: `PROCESS_QUERY_INFORMATION | PROCESS_VM_READ`, `THREAD_QUERY_INFORMATION`, Toolhelp,
VirtualQueryEx, ReadProcessMemory, NtQuerySystemInformation. Records threads (tid, Win32 start address, creation time), handles
with a per-type breakdown (SystemExtendedHandleInformation + ObjectTypesInformation type names; the self-check asserts every
type resolves and the listed count equals GetProcessHandleCount, so unlike the notes' census the breakdown is checked), the
region map, private / image / mapped totals, and FNV hashes of every committed writable 4 KB page. One TS3W snapshot takes
2.8-4.2 s for ~460k pages [verified].

### 3.1 Run: DXVK job, 2026-11-15 [verified]

Job `bp-l8-dry-rerun` of chain-reruns-1115 (Baseline-BP-Spring, 10 min profile, master-merge-1115 set). Snapshots at 18:33:11
PHT (~2.5 min after ready) and 18:40:35 PHT (442 s apart), plus a mid one at +36 s. NvRemixBridge.exe was not running: this
chain uses DXVK, so TS3W holds its own GPU device (nvoglv32.dll 9 threads, d3d9.dll 12 threads). The bridge-arm census is §4's queue.

| TS3W.exe | start | end (+442 s) | churn |
|---|---|---|---|
| Threads | 163 | 156 | 1 created (ntdll thread pool), 8 exited: 5 frida-agent (harness probe detach), combase, mswsock, 1 private start |
| Handles | 1,614 | 1,601 | 6 opened (File), 19 closed (Event 7, Thread 6, File 4, Timer 1, Section 1) |
| Private committed | 1,721 MB | 1,765 MB | 33 allocations made (incl. mapped below: 79 MB), 44 freed; commit +19 / -22 MB inside kept ones; 0 re-protected |
| Image | 430 MB | 413 MB | frida-agent.dll unloaded (17.6 MB, harness) |
| Mapped | 70 MB | 68 MB | 133 views mapped, 89 unmapped: unnamed (pagefile-backed) PAGE_READWRITE sections, ~55 MB live |
| Writable pages | 1,794 MB | 1,836 MB | 690 MB of 1.75 GB compared changed (39%); 481 MB (27%) already after 36 s |

Handle types at start: Event 513, EtwRegistration 257, File 240, Thread 173, Key 86, Section 71, Semaphore 70,
WaitCompletionPacket 62, Mutant 54, IoCompletion 32, ALPC Port 20, rest < 20. Thread starts: msvcr80 98 (EA/Mono
`_beginthreadex`), frida-agent 14, d3d9 12, ntdll 10, nvoglv32 9, ts3native 4 [verified].

Reading [inferred unless marked]:
- Threads and handles: low churn. The game's own thread set is nearly fixed over 7 min; the moves are a thread-pool worker
  and harness (Frida) threads. Not the "threads created and exited every job" blocker.
- Unnamed read-write mapped views: the main open problem. ~18 views/min come and go; a view unmapped after the snapshot has
  its section handle closed, so a rewind cannot re-map it from outside without duplicating the section handle at freeze time.
  Owner unknown (candidates: DXVK, Frida, EA streaming); the bridge-arm census tells whether it is the renderer.
- Memory: rewind writes back the whole ~1.8 GB writable set anyway; 39% dirty pages means no win from dirty-only copies.
- The DXVK arm cannot be rewound in process at all (GPU device in TS3W) [verified: nvoglv32 + d3d9 threads present].

## 4. Decision and queue

Rodney 2026-11-15: in-process rewind first, VM only as fallback with the exact blocker. The census shows no hard blocker for
threads or handles; the open items are the mapped-view churn and the missing bridge-arm numbers. Next measurement, RUN FIRST
after chain-reruns-1115:

- Queue `tools/harness/queues/rewind-census-bridge-1115.json` (IP, 10 min, Apex + bridge Bin state, master-merge-1115 set;
  dry-run ok). Chain `probe-out/queue/chain-rewind-census-1115.sh` (turbo-compat snapshot / state apex / restore, starts
  `rewind-census.ts watch` before the job). Not started.
- Judge: TS3W and NvRemixBridge thread / handle / allocation churn; whether the unnamed RW views remain without DXVK.

Changes that would let one world load serve many A/B games (describe only; queue.ts is not changed during the chain):
- queue.ts: a job kind `run.rewindGames: { n, profile }` that keeps the game up after the first `ready`, and per game: snapshot
  once, then per arm rewind, re-read switches (ini reload where the switch is live, else arms must be load-time-equal), run the
  profile window, collect counters; row per game with the shared load.
- profile-world.ts: a `--no-load` mode that starts from "in world" (skip cycle.ts --save, keep seed_rng and test_env), and
  agent reconnect after each rewind (the agent socket state is rewound with memory; the notes list it as a risk).
- Sound off for these jobs (DirectSound + WASAPI threads hold device state the rewind does not restore) [inferred].

## 5. Rewind spike: first lane (history)

The first census lane did not build the spike. It was built later the same day (commit 87baa5e7) and is now §8. The design stays
Dalexlol's sketch (notes, "Rewind design sketch"); the census added what it must handle: thread-pool threads coming and going,
the unnamed RW view churn (duplicate section handles at freeze), Frida detach (run without the probe agent), and the WOW64
per-thread 64-bit state.

Prior art in this repo: `native/worldimage` (docs/123 §8) already suspends TS3W at a cut and dumps private memory + writable
sections for the Mono world image (capture only, into another process) [verified: worldimage.cpp header].

### 5.1 Bridge-server rewind mode (proposal for Apex, not built)

The bridge is Apex Radiance's; this is a patch we would propose with proof, built in our repo off by default, never shipped:
while a snapshot exists, resource frees are tombstoned, the first Lock/Update of a resource after the snapshot keeps a copy of
the old contents (copy on write); on rewind the server revives tombstoned resources, drops resources created after the
snapshot and puts the old contents back, then acks the client [inferred, Dalexlol's sketch]. Proof needed first: the bridge-arm
census (§4) and a working client-side rewind on a toy.

## 6. Fallback: VM screening route

Only if the bridge census or the spike hits a hard blocker (name it here when it does). Facts (Rodney, 2026-11-15): VMware
Workstation 26.0.0 installed, `vmrun` works, the VM would live on D:, Hyper-V and VBS are active on the host (Workstation then
runs on the Windows hypervisor platform: slower, [inferred] 3D acceleration may be limited), no Windows guest yet.
Setup: Windows evaluation guest on D:, Steam + TS3 + our pair, plain D3D9 (no DXVK, bridge or Apex in the guest
[community-reported]), take a VM snapshot in world after load, `vmrun revertToSnapshot` per game. Screening only; final runs
stay on the bridge copy.

## 7. Decisions for Rodney (answered 2026-11-15 unless marked open)

1. Run order: `rewind-smoke-1115` (§10) after chain-mono-1115, via `probe-out/queue/chain-rewind-smoke-1115.sh`. Keep the experimental override job, run it LAST (queue order plan, plan-probe, strict, override). Done.
2. Sound: accept `--allow-audio` for the smoke (all four jobs pass it). Then find a real sound-off start: OPEN, see 2a.
3. Probe detach/attach (§9.2): build AFTER the smoke run, as the next task (PLAN.md). Not built now.
4. `--reap-workers`: allowed in all smoke jobs.
5. `--recreate-views`: allowed in all smoke jobs (risk: it cannot be shown from outside that nothing else shares that memory, §8.1).
6. Pinning files (§11): not asked; stays accepted for test windows without saving.
7. ts3native `[Rewind]` hook (§9.1): not now. Build only if the smoke's refusal reasons show it is needed.
8. Under the RTX Remix bridge the renderer process is not rewound; the tool refuses (shared views). Needs the bridge-server mode of §5.1 (Apex).

Flags per job: all jobs `--allow-game --no-coop --allow-module frida-agent --allow-audio --reap-workers --recreate-views`; plan jobs add `--plan-only` (plan also `--no-view-probe`); override adds `--allow-shared-views --allow-gui`. strict therefore keeps only the shared-view and window guards.

### 2a. Sound-off research (open item, static only, 2026-11-15)
- Known: `ts3probe.py ensure_audio_off` sets voice/soundfx/ambient/music level 0 and mute 1 in Options.ini; devices and dsound/AudioSes/MMDevAPI stay loaded (§8.6). A new `lastdevice` resets Options.ini (docs/236 round 4).
- Web search (EA forums, Steam): no documented Options.ini key or launch argument that disables the audio device [community-reported: none found].
- Static string scan of `game-copy/bin/TS3W.exe` (ASCII): a bare string `nosound` exists, plus `OverrideAudio` and `XInputGetDSoundAudioDeviceGuids`. `nosound` is a candidate launch argument (`-nosound`) [inferred: string only, not proven an argument; xref it in Ghidra and find the reader]. No `-noaudio` or Options.ini device key found.
- Next (not done): xref `nosound` and `OverrideAudio` in Ghidra on a game copy; if a command-line reader, test `-nosound` in one short game job and check that dsound/AudioSes are not mapped (rewind-census module list). Fallbacks: disable the playback device for the test user (Windows, outside the game) or a stub dsound.dll in the game-copy Bin.

## 8. The rewind tool and its guards (2026-11-15) [verified on the toy unless marked]

Files: `tools/harness/rewind/rewind-spike.cpp` (x64 host), `rewind-selftest.inl` (its toy selftest), `rewind-toy.cpp` +
`rewind-toy.h` (x86 toy and the shared cooperation block), `build.cmd` (builds both, runs the selftest; `build.cmd <case>` runs
one case). `node tools/harness/rewind-smoke.ts --self-check` does the same from `tools/selftest-all.ts` and skips without MSVC.
Guard: only `rewind-toy.exe`, or `TS3W.exe` with `--allow-game`; 32-bit targets only. Test-only, never for players.

Commands: `selftest <toy> [case]`, `cycle <pid> <runMs> <n> [options]`, `serve <pid> [options]` (stdin: `snapshot`, `rewind`,
`plan`, `ticks <n>`, `quit`; one `result {json}` line each with code, reasons, ms per phase, counts).

Rule of the tool: a rewind is planned first with all threads suspended. Every reason to refuse is found in the plan, before
anything is changed: exit code 2, threads resumed, the target plays on, the harness reloads the world. After the first change a
failure cannot be undone, so the tool ends the target (code 3): a half-rewound process never runs on. After a rewind that went
through, the tool checks it before it resumes anything (§8.7).

Snapshot content: region map below 4 GB; every committed page (also read-only, no-access and guard pages, read with a
protection change that is put back), except the kernel's shared page at 0x7FFE0000 and views mapped without write permission;
kept in a delete-on-close temp file mapped into the host (not in host RAM). Thread contexts (WOW64, all parts), suspend counts,
priorities. All handles duplicated into the host. States of events, semaphores and mutexes. File positions.

### 8.1 Mapped views

- No read-only call links a view to its section. Measured on Windows 11 26300: `QueryWorkingSetEx` reports share count 7 for
  every section page, mapped once or three times, and no page priority, so it cannot serve as a proof [verified, experiment].
- So, with the target suspended: a file-backed view is matched to a section handle of the same file whose bytes are equal at
  exactly one 64 KB step. A pagefile-backed writable view gets its last byte flipped and put back; the one (section, offset)
  whose byte follows both times is the same memory. `--no-view-probe` skips this one write; such views then stay unpinned.
  Risk of the probe [inferred]: if another process writes that same byte within the few microseconds, its write is lost.
- Rewind: views made after the snapshot are unmapped (modules loaded after it too). A pinned view that is gone, or sits at the
  same base on other memory (probed again), is mapped again from the pinned section at the same base and offset, then its bytes
  are restored. Toy: `views` (2 views of one section incl. one at offset 64 KB unmapped; section handle closed too; another
  section mapped at the same base).
- Refused: a view (or module) unmapped after the snapshot that has no section handle. Toy: `views`, "no section handle is left".
  `--recreate-views` maps a fresh pagefile section with the snapshot bytes instead (toy: same case); this is right only when no
  one else maps that memory, which cannot be shown from outside [inferred]. Also refused: pages committed inside a kept view.
- Refused at the snapshot: a writable pinned view whose section has a name or more handles than the target's own (shared with
  another process: IPC, a renderer bridge; the other side is not rewound). `--allow-shared-views` overrides. Toy: `refusals`
  (named section; and the real sound stack, which shares a section with the audio service). Not seen by this check: a section
  another process mapped and then closed its handle to [inferred].
- A kept view without a pin is counted (`viewsUnverified`): its bytes are restored, its identity is not checked.

### 8.2 Threads in kernel waits

A thread is "waiting" when its 64-bit side stands just behind a `syscall` instruction; the 32-bit stub it came through gives the
system call by name (export tables of the 32-bit ntdll and win32u). Stub shape `mov eax / mov edx / call edx` with the saved eip
behind the call [verified on the toy, Windows 11 26300].

- Snapshot is taken only when every thread is running 32-bit code or sits in a call that only waits (NtWaitForSingleObject,
  NtWaitForMultipleObjects, NtDelayExecution, NtRemoveIoCompletion(Ex), NtWaitForWorkViaWorkerFactory, NtWaitForAlertByThreadId,
  NtWaitForKeyedEvent, NtUserGetMessage, NtUserWaitMessage, NtUserMsgWaitForMultipleObjectsEx), and no running thread has live
  upper vector registers (a WOW64 context cannot carry them). The tool resumes, waits a few ms and tries again up to 40 times,
  then refuses. Toy: `refusals` (AVX loop: refused).
- Rewind, per thread: same wait as at the snapshot (eip, esp, ebp, ebx, esi, edi and 6 stack words equal): left alone
  (`threadsLeft`). Running now: context written back; if it was waiting at the snapshot, eip is set to the start of the stub,
  so it calls the same wait again (`threadsRestarted`). In a Sleep of at most 1 s now: context written, it takes effect when
  the Sleep returns (`threadsSetLate`). Toy: `waits` (all three; the restarted waiter is signalled afterwards and wakes).
- Refused: a thread now in any other call (toy: a second infinite wait, "at the snapshot it was"); a thread at another
  user-callback depth than at the snapshot, read from WOW64 TLS slot 5 of the 64-bit TEB (toy: window thread inside a
  SendNotifyMessage callback) [slot meaning inferred from WOW64, behaviour verified on the toy].
- Suspend counts and priorities are put back. Kernel object states: events and semaphores are set back to the snapshot state;
  a mutex whose owner changed is refused (ownership cannot be given from outside). Toy: `memory`.
- Known gap [inferred]: a wait that had just completed but not yet returned at the snapshot instant looks like a pending wait;
  a restart then waits again and that one wake-up is lost. The quiesce hook (§9.1) makes the window very small.
- Restarted relative timeouts start over (a 5 s wait waits 5 s again).

### 8.3 Threads created or exited

- A thread that exited after the snapshot: refused (it cannot be made again). Toy: `threads`.
- A thread made after the snapshot: refused. Toy: `threads`.
- Pool workers made after the snapshot, idle in NtWaitForWorkViaWorkerFactory with a start address in ntdll and owning no
  mutex: refused by default; `--reap-workers` ends them. Why that is safe [inferred, toy-proven]: all their user-mode state
  (stack, TEB, pool bookkeeping) is thrown away by the rewind anyway, they hold no kernel object, and the kernel removes them
  from the worker factory at exit. Toy: 8 workers reaped, the pool runs new work after it. The kernel frees their stacks itself
  [verified: the tool's own free then found the range gone].
- The Frida probe: a snapshot or rewind is refused while `frida-agent*.dll` is loaded (its threads and its session with the
  host would be rewound under it). `--allow-module frida-agent` overrides for the smoke. Toy: `refusals` (module guard).

### 8.4 Handles

- Snapshot: every handle is duplicated into the host (the objects stay alive). Kinds that cannot be duplicated (ETW
  registrations: 38 of the toy's 135 handles) are recorded by value, type and access only.
- Rewind: handles opened after the snapshot are closed in the target. Handles closed after it are put back at the same value:
  the host duplicates the pinned object into the target until the wanted value comes up and closes the rest (works because the
  value is free again) [verified on the toy, also when the value was reused by another object]. Each kept handle is checked to
  be the same object (`CompareObjectHandles`).
- Refused: a closed handle of a kind that cannot be duplicated (toy: `files`, EventUnregister); a new handle that is protected
  from close (seen when a thread turns into a window-system thread).
- File positions: recorded for disk files and put back for handles without write access. Queries run on a helper thread with a
  300 ms limit and `CancelSynchronousIo`, because a query on a synchronous handle with a read pending in a suspended thread
  would wait forever. Toy: `files`.

### 8.5 Time

The cooperation block (§9.1) carries `skewQpc`. The host sets it so that the target's clock (real time minus skew) continues
from the snapshot instant after a snapshot freeze and after a rewind. Toy: with the fix 0 clock jumps over 300 ms across 3
rewinds; with `--no-time-fix` the toy sees the jump (`refusals`, last case). For the game this needs the ts3native clock hooks
(§9.1, design only). Until then: rewind while paused, unpause after; what a real-time jump of minutes does to the paused game
is not measured.

### 8.6 Sound, window system, other state outside the process memory

- Sound: refused when a thread starts in dsound, AudioSes, MMDevAPI, wdmaud, XAudio or OpenAL, or the cooperation block reports
  an open device. `--allow-audio` overrides. Toy: `refusals` (real `waveOutOpen`, and the flag). Game fact: `ts3probe.py`
  `ensure_audio_off` only mutes (levels 0, mute 1); dsound.dll, AudioSes.dll and MMDevAPI.dll were mapped in the 11-15 census
  snapshot [verified: read]. Whether sound threads exist then is what smoke job 1 reports.
- Window system: refused when the GDI or USER object count differs from the snapshot (`--allow-gui` overrides). Toy: `waits`.
- Write-watch allocations (their dirty bits cannot be put back): refused at the snapshot. Toy: `refusals`.

### 8.7 Verification after each rewind (before any thread is resumed)

Region map equal to the snapshot's (state, protection, type, allocation; a written copy-on-write page counts as read-write);
every kept byte read back and compared, plus a 64-bit hash equal to the snapshot's (`hashEqual`); handle set, object
identities, file positions, event / semaphore / mutex states; thread count and the contexts that were written. A mismatch ends
the target (code 3). Determinism: `ticks <n>` rewinds and lets the target run exactly n ticks through the cooperation block
(`parkAtTick`); the toy gives the same counter, RNG state, allocation count and block addresses in two runs (`basic`). For the
game the same check is: same seed (`seed_rng`), same tick count, equal profile rows; `rng-compare.ts` today compares run
metrics (pick overlap, variance), not state hashes, so an agent `state_hash` command would have to be added [inferred].

### 8.8 Hardening

- Refusals and normal ends resume the threads. A watchdog child process holds a handle to the host: if the host dies with the
  target only suspended it resumes exactly the threads the host had suspended; if the host dies mid-rewind it ends the target.
  Toy: `watchdog` (both).
- Timing per phase in every result line. Toy (18 MB, 9 threads): snapshot freeze 5 ms, copy 18-40 ms; rewind memory 7-9 ms,
  verify 11-16 ms. Game estimate [inferred]: about 2.3 GB to copy once and to read twice per rewind, a few seconds.
- Toy selftest: 8 cases, 87 checks, about 20 s; run 6 times in a row without a failure.

## 9. Design, not built

### 9.1 ts3native `[Rewind]` cooperation hook (default off)

Protocol, as the toy implements it (`rewind-toy.h` `RewindCoop`, named mapping `Local\rewind-coop-<pid>`): the host sets
`request`; the target parks at the next tick boundary and sets `parked`; the host refuses if that does not happen within
`--quiesce-ms` (toy: `refusals`, "did not park"), or if there is no block ("no cooperation block"). `parkAtTick` parks after
an exact tick count; `skewQpc` is the clock offset; `audioOn` reports an open sound device. For TS3W the tool requires the
block unless `--no-coop` is given (the smoke uses `--no-coop` and pauses through the agent).

ts3native side: `[Rewind] Enabled=0`, read with `GetPrivateProfileIntW` like `[StallWatch]`. Only with 1: create the mapping
and add one callback with `SimPumpAdd` (`native/ts3native/simloop.cpp`, once per frame on the sim thread before the frame
limiter; it is installed only by its first caller, so the default path is untouched) [verified: read]. The callback parks in
a `Sleep(1)` loop while `request` is set. Still to find before `parked` may mean "render and streaming idle": the render
thread's frame boundary and the streaming queue depth [inferred, not located]. Clock: ts3native has no hook on timeGetTime,
QueryPerformanceCounter or GetTickCount today [verified: read]; the hooks would subtract `skewQpc`. Estimate: park only about
1 h of agent work plus one game check; clock hooks and the idle checks need static work first. It needs a game run to prove,
so it was not built in this lane.

### 9.2 Harness changes (queue.ts is not touched while a chain runs)

- ts3probe.py: `detach` and `attach` endpoints (the session is dropped and made again; `agent.js` `findMailbox` already
  re-scans for the mailbox). The agent's mailbox is a managed byte[] in game memory, so a rewind puts it back to the snapshot
  state: the harness must have no command in flight at the snapshot and must re-read the mailbox after a rewind.
- queue.ts job kind `run.rewindGames: { n, profile }`: after `ready`: pause, detach the probe, `rewind-spike serve` `snapshot`;
  per game: attach, set the arm's switches, `seed_rng`, unpause, profile window, pause, collect counters, detach, `rewind` (or
  `ticks <n>` once the hook exists); on code 2 or 3 fall back to a normal restart and reload, and mark the row.
- profile-world.ts `--no-load` (start from "in world"), as in §4.
- ts3native.log and other files the game appends to are not rolled back: rows must be read per game before the next rewind.

## 10. Game smoke queue (not run)

Order and flags: see §7. Chain: `probe-out/queue/chain-rewind-smoke-1115.sh` (waits for chain-mono-1115, builds the tool, runs the queue). Next task after the smoke: probe detach/attach (§9.2).

`tools/harness/queues/rewind-smoke-1115.json`, dry-run ok, RUN FIRST after chain-reruns-1115:
`node tools/harness/queue.ts tools/harness/queues/rewind-smoke-1115.json --no-smoke` (build first:
`tools\harness\rewind\build.cmd`). Four `run.script` jobs of `tools/harness/rewind-smoke.ts` on Baseline-BP-Spring, each
about 6 min, stop at the first FAIL: (1) `plan`: nothing written into the game, lists the work and every reason to refuse;
(2) `plan-probe`: plus the one-byte view probe, gives pinned vs unpinned views; (3) `strict`: real snapshot and rewind with
every guard on, a refusal is the expected result; (4) `override`: sound, shared-view, window, worker and unpinned-view guards
off, experimental. Rows: `probe-out/rewind/smoke-1115-<mode>.jsonl`. Results go here.

## 11. Still unguarded

- The renderer: GPU device state in TS3W (DXVK arm), or the bridge server process (bridge arm, refused through its shared views).
- Files on disk written after the snapshot (logs, caches) are not rolled back; positions of writable handles are left alone.
- Pinned handles keep files, sockets and pipes open in the host while the game thinks it closed them.
- Timers, I/O completion queues, pending APCs and pending overlapped I/O are not captured.
- Window-system objects are only counted, not compared.
- Sockets: the kernel side of a connection is not rewound.
- Thread affinity, and memory above 4 GB (the 64-bit side of WOW64) are left as they are.
- A wait that completed at the exact snapshot instant (§8.2), and a second process that mapped a section and closed its handle (§8.1).

## Spike on the toy process, first version (2026-11-15, history)

The first version (commit 87baa5e7) suspended the threads, copied writable memory and the region map, and on rewind restored
the region map, memory and contexts; it refused when the thread set changed and only counted unmapped views. 3 rewinds on a
single-thread toy came back exact. §8 replaces it.
