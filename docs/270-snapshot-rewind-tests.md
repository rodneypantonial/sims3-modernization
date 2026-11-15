# 270. Snapshot / rewind for faster, identical-start test games

2026-11-15. Design input: Dalexlol's rewind notes of 2026-11-14 (GitHub alexvixell35-stack, "Faster, steadier tests: snapshot /
rewind instead of reloading"). The idea, the option list, the phase timings and the rewind design sketch are his; this doc adds
the read-only churn census (§3), the decision (§4) and the fallback (§6). Test-only, never for players.

Status: census tool built and run on one DXVK job [verified]. Bridge-arm census queued, not run. In-process rewind spike NOT built
(§5). No game was started by this lane.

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

## 5. Rewind spike: not built in this lane

The toy-process freeze / rewind spike (suspend, save contexts, copy memory to an x64 host, free / re-commit regions, write back)
was started in this lane and stopped: the agent session refused to produce the tool that writes memory and thread state into
another process. Nothing of it was committed. Needs Rodney's call (§7). The design stays Dalexlol's sketch (notes, "Rewind design
sketch"); the census adds what the spike must handle: thread-pool threads coming and going, the unnamed RW view churn (duplicate
section handles at freeze), Frida detach (run without the probe agent), and leaving the WOW64 per-thread 64-bit state alone.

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

## 7. Decisions for Rodney

1. The spike (§5): build it outside this agent lane (by hand or another tool), or go to the VM fallback.
2. Run `chain-rewind-census-1115.sh` after chain-reruns-1115.
3. Census jobs with the Frida probe on count its threads as churn; allow a probe-off arm for the rewind jobs.

## Spike on the toy process (2026-11-15) [verified]

`tools/harness/rewind/rewind-spike.cpp` (x64) and `rewind-toy.cpp` (x86), built and run by `tools/harness/rewind/build.cmd`.
- Snapshot: suspends all threads (`Wow64SuspendThread`), saves their WOW64 contexts, copies every committed writable region that is not a guard page, records the region map, resumes.
- Rewind: suspends; refuses if the thread set changed; releases private allocations made after the snapshot; re-reserves and re-commits the ones freed after it; decommits pages committed after it; writes the memory back with the snapshot protections; restores the thread contexts. It counts unmapped views but does not re-map them.
- Guard: only `rewind-toy.exe`, or `TS3W.exe` with `--allow-game`, and only 32-bit targets. It is test-only and never for players.
- Toy result: 3 rewinds in a row put the counter and the allocation count back to the snapshot values exactly (for example a 187,289,601 -> 89,599,069 = snapshot). The toy's own checks (counter invariant, contents of the 64 KB blocks it allocates and frees) stayed clean after resuming, and it kept running. Each rewind writes 31 regions / 1.1 MB, and some rewinds re-reserved and re-committed a freed block.
- Not proven yet: TS3W (mapped-view churn, threads in kernel waits, audio, the agent socket). Next step: `rewind-spike cycle <pid> <runMs> <n> --allow-game` on a test copy after the chain, with sound off.
