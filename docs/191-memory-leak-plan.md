# 191. Memory leak detection plan

Status: plan only (2026-10-25), nothing built. Companion to docs/190 (memory metrics spec) and docs/66 (address-space budget).

## Why

TS3W.exe is 32-bit with a 4 GB cap. Players report that long sessions end in Error 12 or a crash on save, and the common workaround is restarting the game every few hours. That pattern points to memory that grows and never comes back. docs/190 found that the release build keeps no per-owner byte counts (EA's allocation tags are dropped, the memory tracker only runs in debug builds) and about 1 GB of private memory has no known owner. Every leak number has to come from our own reads, walks, dumps or hooks.

## What a leak is here

- **Native true leak:** a heap block nothing points to any more and nobody frees.
- **Managed leak:** an object the Mono GC cannot free because something still references it (a static collection, an event listener), although the game never uses it again.
- **Unbounded cache:** entries that are still referenced but never evicted. Not a leak in the strict sense, but freeable memory.
- **World-switch leftovers:** memory that should be released on travel or world change and is not.

## Steps

| # | Step | Kind | What it finds | Tooling | Effort |
|---|---|---|---|---|---|
| 1 | Static script-leak scan | static | static collections with adds but no removes; event subscriptions with no unsubscribe; caches with no eviction, in EA script DLLs and every installed mod | `tools/managed-callgraph.ts` (static-write and event tags, docs/78), `tools/offload-override-scan.ts` style package reading | ~3-5 h |
| 2 | Static native cache scan | static | containers with insert callers but no erase or evict callers; AddRef paths without Release on error paths; for the docs/190 caches first | Ghidra headless (XrefsTo, StoreScan, CallerTree) | ~4-8 h, more false positives |
| 3 | Growth slopes | runtime, passive | which bucket grows at steady play | address-space lines (master 0.36.66) + docs/190 phase 1 `diag: mem` | built / ~2-4 h |
| 4 | World-switch snapshots | runtime, passive | memory left after travel or a world change | `diag: mem` at world unload and after the next load | ~1-2 h |
| 5 | Offline unreachable-block scan | runtime dump + offline | native true leaks: heap blocks with no inbound pointer, grouped by allocation site | process dump from a correctness or soak run (world-image dump, docs/123), conservative pointer scan offline; allocation-site tags from an opt-in allocator hook (docs/190 phase 3) | ~8-14 h + 1-2 runs |
| 6 | Mono class census + root paths | runtime, soak | managed classes whose live count only rises, and the root (static field, event list) that holds them | managed sampler + Mono runtime map (docs/57, docs/130), Boehm heap walk | ~6-10 h + 1-2 runs |
| 7 | Cache entry ages | runtime | cache entries untouched for hours but never evicted | docs/190 phase 2 counters | with docs/190 phase 2 |
| 8 | Soak queue | runtime | the above over 2-4 h of unattended play | existing soak jobs + memory lines | ~1 h to set up |

Order: 1 (cheap, covers mods), 3 and 4 with the docs/190 phase 1 build, then 5 and 6 in soak runs, 2 and 7 as follow-ups.

## Ownership

Script and mod leaks are ours to find; fixes in mods go upstream (NRaas: patches, never copied code, docs/184). Native engine leaks and cache caps are Apex Radiance's area (engine, allocator, memory): we measure and send PRs or reports. Our own code (worker threads, P5/P6 clone, pools) is checked by the same soak runs.

## Prior art

To be filled from the online research (next step): known Sims 3 memory leak reports and fixes, what NRaas ErrorTrap and Overwatch clean, S3SS and S3PP memory features, community tools.
