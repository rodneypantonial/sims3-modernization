# 186. Apex Radiance draw-pass crashes during a lot-streaming camera pan (2026-10-24)

Static triage only (2026-10-24). No game or queue run was made for this doc; a separate live "Apex alone" run (ts3native parked) was going on at the same time, and its result is not in here. Sources:

- EA's reports `xcpt <machine> 26-10-24 18.35.02.txt`, `18.37.37`, `18.40.01`, `18.45.49` and `19.26.31` (registers, printed call stack, 512-528 bytes of stack data, module list)
- capstone on the Steam 1.67 exe copy; Ghidra headless (`DecompileTo.java`, `XrefsTo.java`) on the read-only TS3 project
- the Apex Radiance v2.15.3 binary that was tested (`ApexRadiance.asi`, loaded at `0x68490000` in all five reports), disassembled at the frame address. The Apex source is their public repo at HEAD 2026-10-23, which is also v2.15.3 (`apex_version.h`)
- our ts3native log of the 19.26 run (`probe-out/apex/triage-B-noprof-ts3native.log`), the runner summaries in `probe-out/apex/`, `tools/hook-sites.ts`, docs/68, `S3SS.toml`, `ApexRadiance.toml`

Tags: **[verified]** = read in the disassembly, a report, a log or source; **[inferred]** = reasoning, still to confirm.

## Summary

- **What crashes:** the main-thread draw of render-set entries in `Renderer_DrawMainRenderSets 0x6F0DB0`. In all five crashes the game's draw code reads or writes through a NULL or garbage sub-object of the entry it draws (model resource, shader binding, effect instance). It is not one bad function: there are four fault sites in three draw paths [verified].
- **Apex's frame:** `ApexRadiance.asi+0x292BE4` is the return address inside `RigTracker::ModelDrawHook` (`features/rig_tracker.cpp`), a detour of the SceneModel part draw `0x6F6250` that only saves and clears its own rig global, raises a depth counter, stores the thread id, calls the game's function with the same `this` and arguments, then restores. It passes no Apex-owned or cached pointer into the draw [verified: binary matches the source byte for byte]. It is live in 2 of 5 crashes (18.35, 19.26). In the other three the same word at stack `0x1AAE0C` is residue from an earlier model draw at the same depth [verified: frame layout]. So Apex's frame shows only that a model was being drawn; it is not the cause by itself.
- **Ours:** no feature that ts3native 0.36.37's release ini turns on has a hook in the renderer, the scene graph, the effects system or the material code, and none frees or parks a render object. Each feature's verdict is in §3 [verified for the code paths, inferred for timing effects].
- **Verdict: Apex side or a game race that Apex's camera-motion features expose, not ours [inferred].** The pattern (lot streaming plus a camera pan, Apex on, several different NULL sub-objects of drawn objects) matches Apex's default-on features that change the order of scene and lot work only while the camera moves: Spread New Objects Over Frames (`SceneNodeBudget`, which defers the scene's pending-node drain) and Lot Lighting While Moving (`LotLightingMotion`, which also cuts a streaming lot's build slice to 6 ms). Neither is proven to be the cause. The open "Apex alone" run and two one-switch runs (§5) decide it.

## 1. The five crashes

All five run on the main thread (stack around `0x1AAxxx`, the frame loop `0x50B2F2` -> `0x50EDAE` -> `0x7EBBDD` -> `0x6F2052` -> `Renderer_DrawMainRenderSets 0x6F0DB0`). Free address space was 1152-1395 MB, so this is not memory exhaustion [verified reports].

| Report | Fault | Faulting function, field | Drawn through | Apex frame live |
|---|---|---|---|---|
| 18.35.02 (ts3native 0.36.8, P5 ini) | read `0xE0` at `0x68EEF0` | `0x68EEF0` returns bit 5 of `[this+0xC0]`; `this = 0x20` (a NULL base plus `0x20`), loaded from the local `[esp+0x20]` at `0x6F6B57` in the model part draw `0x6F6250` | draw-list virtual call `0x6EE872` (`call [vtbl+0x18]` in `0x6EE5E0`) -> Apex hook -> `0x6F6250` | yes: `ebp 0x1AAE08` = `0x6F6250`'s frame, `[ebp+4]` = asi+`0x292BE4` |
| 18.37.37 (0.36.8) | read `0x44` at `0x6C93D0` | getter of `[this+0x44]`, `this = 0`: at `0x6FA2CA` the object draw `0x6FA0B0` asks `0x6DB810` for the resource behind its member `+0x210` and gets 0, then reads it at `0x6FA2DB` | `0x6EE872` -> `0x6FA0B0` (another drawable's slot `+0x18`; it calls `0x6F6250` itself later) | no: `[esp] = 0x6FA2E0` and `ebp 0x1AAE20` belong to `0x6FA0B0`; asi word at `0x1AAE0C` is residue |
| 18.40.01 (0.36.8) | write `0x2AC` at `0x71D56E` | Swarm effects list draw `0x71D440` (one caller, `0x71D677`): render entry `edi` (0x50 bytes, array `[this+0x3110]`), its effect instance `[edi+4] = 0`, store of `[edi+0x14]` into instance `+0x2AC` | `0x6F0E73` -> `0x71D440` (no draw-list virtual call) | no (residue). Frida agent also in the process (stack residue) |
| 18.45.49 (0.36.8) | same as 18.40, `0x71D56E` | same | same | no (residue) |
| 19.26.31 (0.36.37 release ini) | read `0xF` at `0x68FDB4` | shader parameter binding update `0x68FD80`: `0x68E8F0` looks up key `[ctx+0x30]` in the binding's table `[this+0x50]` / count `[this+0x54]`; with key 0 it returns the table pointer, here `0xFFFFFFFF`, then reads `+0x10`. The binding object (`this = 0x17001AC8`, from the effect's list `+0x40` walked by `0x6DAC50`) holds garbage: freed or overwritten | Apex hook -> `0x6F6250` -> material draw `0x6F4D40` (vtable slot at `0xFF988C`, "pickdefault"/"shadererror" fallbacks) -> `0x6DAC50` (effect state 2/3) -> `0x68FD80` | yes: asi+`0x292BE4` live under `0x6F4DA7` |

Notes [verified unless marked]:

- `0x6DAC50` uses `ebp` as a general register, so EA's printed stack for 19.26 is incomplete; the frames above are from the call sites.
- The 19.26 stack data below the live frames holds return addresses of the lighting code (`0x6A067B`, `0x6A4C5D`, `0x6A6583`, `0x6A79BF`, `0x6AD3FD`, `0x6B4349`, `0x6B9129`, `0xADCB42`): residue of the lot and room light update that ran earlier in the same frame on this thread. This fits the "within 0.5 s of Apex lamp log lines" note, and shows nothing more.
- 18.28.54 (same day, not part of this set) is another thread (`esp 0x4C92FDF4`), `0x5EE23C`, no Apex word: not triaged here.
- The fault sites are all game code; none is in Apex or ts3native.

## 2. Apex's frame `asi+0x292BE4`

The function at `asi+0x292BB0` (relocated `0x68722BB0`), from the binary: `inc [depth]`, read `fs:[0x24]`, save `[rig]` and set it to 0, store the thread id, call `[oModelDraw]` with `ecx` and the two stack arguments unchanged, `dec [depth]`, put `[rig]` back, `ret 8` [verified]. That is `RigTracker::ModelDrawHook` in `features/rig_tracker.cpp` exactly (`g_rig`, `g_depth`, `g_drawThread`, `oModelDraw`), a detour of `FUN_006f6250` (vtable `0xFF97F8` slot `+0x18` = `0xFF9810`; direct callers `0x6F847E`, `0x6FA33A`, `0x6FA3B3`) [verified: xrefs]. Its companion `BinderThunk` (call site `0x6F68C5`) records the rig pointer the game binds; `CurrentRig()` / `CurrentMode()` give it to Apex's lamp code during the draw, and `ReadMode` reads it under `__try` [verified source].

So, for question 1 of the task: **Apex does not call into the draw path with objects it keeps.** The hook neither keeps nor passes a light or lot pointer; the objects that fault are the game's own (entry -> model / material / effect). Apex's lamp code reads the rig the game itself just bound, inside the same draw. Whether Apex keeps cached light or lot pointers elsewhere (level light share, lot light bridge, room light queue) that could go stale was not followed: none of those functions is on any of the five stacks [verified stacks], and the faulting objects are not lights.

## 3. Can ts3native 0.36.37 (release ini) reach these objects?

Source: the 19.26 ts3native log lists every installed hook; `node tools/hook-sites.ts` lists every literal address in our source. Enabled hooks lie in routing (`0x61C0xx`-`0x6583E0`, `0x74D040`-`0x7929F0`, `0x829410`-`0x8361B0`), physics realm gate sites (`0x6819B0`-`0x686FD0`, docs/33: the routing physics world, not drawing), lock and host call (`0x4E16F0`, `0x4E17B0`, `0xD75FA0`), object destroy (`0x939420`), world lot index (`0xC68680`, `0xC688A0`), save (`0xAAC110` and 5 save-write call sites), the decompress call `0x4EC065`, the water JPS call `0x6207FB`, the GC immediates `0xE4A1D8`-`0xE4E168`, and the two transitions `0xEC1180`/`0xEC11B0`. Our only literals in `0x6E0000`-`0x720000` belong to `verify`, `jobqueue`, `steerro`, `rtoro` and `unseen`, all off in this ini [verified log + tool output].

| Feature (release ini) | What it touches | Can it free, destroy or delay-destroy what the renderer or Apex touch? | Tag |
|---|---|---|---|
| GC (`InitialHeapMB`, growth step) | three immediates in Mono's GC heap sizing | no native render object; it changes only when Mono collects. A finalizer that releases a native object runs at the game's own point, as without us | cannot reach (code) [verified]; timing only [inferred] |
| WaterJps | call `0x6207FB` in the route search's water grid, sim/worker thread | no object lifetime | cannot [verified] |
| Decompress `RefpackHook` | call `0x4EC065`: decodes RefPack into the game's buffer, any thread | writes the decoded bytes of every resource (models and materials too) and frees nothing. Wrong bytes could in theory corrupt a model, but the decoder is deterministic: a wrong decode would fail the same resource every time, not only during a pan with Apex; this run shows `fails 0`, earlier verify runs 0 mismatches. S3SS's `RefPackDecompressor` is on too | cannot free; corrupt data not supported [inferred] |
| SaveWrite | 5 save-write call sites (the write-phase timing site stood down for Apex `MemoryGuard`) | save path only; the job does not save | cannot [verified sites; no save inferred from the job steps] |
| RouteAsync, RouteGate (25 sites incl. `ObjectService_DestroyById 0x939420`, `Realm_AddShape`/`RemoveShape`/`LooseQuadTree_Reinsert`), Discourage (`DestroyApply`, `DeadSweep`), DeferFootprint | routing planner, routing world `+0x918`, physics realm shapes; sim and route worker threads | the gates wait, then run the game's own function; `0x939420` destroys exactly as the game does, only later on the sim thread (`DestroyPark=0`: no park in this ini; the log has no "destroy park" line). `DestroyApply` replays queued routing footprint removes before that destroy. A later destroy keeps an object alive longer; it never frees a render object early | cannot free early [verified]; a later destroy only shifts timing [inferred] |
| RefcountGuard | release calls `0x82F098` / `0x82F45C` in the routing obstacle query | keeps the reference until the query's caller returns: an object lives longer, not shorter | cannot free early [verified] |
| LotRemoveGuard | `LotRouting_RemoveObjectFootprints 0x635700` (lot-0 bound check) | routing footprints only | cannot [verified] |
| OptsInit | `RoutePlanOptions` constructor `0x652BF0` (two hub fields start at 0) | route options only | cannot [verified] |
| crash log (first-chance logger) | logs the first 16 exceptions | changes no state | cannot [verified] |

Evidence beyond the code: four of the five crashes ran the old 0.36.8 with the P5 ini and one ran 0.36.37 with the release ini, two different sets of routing features, with the same kind of fault on the same draw pass [verified reports + log]. No earlier crash in docs/67 or elsewhere in `docs/` faults at these four sites [verified grep]. The Apex first-chance AVs at `asi+0xDCD78` on the sim thread in our 19.26 log (11 logged; the logger keeps only the first 16 exceptions; Mono IC frames `0xD7D5B1`, `0xC8DC48`) were handled: the process ran on for minutes after them [verified log]. They are not the crash.

## 4. Which Apex features fit

What the five faults have in common: the main thread draws an entry whose model resource, shader binding or effect instance is NULL or garbage, during a camera pan over lots that stream in. The game draws what the cull and sort jobs put into the render sets (docs/46); an object whose scene node or lot data is half built or half torn down at draw time gives exactly these faults [inferred]. Apex features on by default in these runs (the 19.26 run is the runner's `file-list-cache-1-off` variant: `[patches.FileListCache] enabled = false`, the rest at defaults [inferred from the variant name and the toml the runner writes]) that change ordering only while the camera moves:

| Apex feature (default on) | What it changes while the camera moves | Fit |
|---|---|---|
| Spread New Objects Over Frames (`SceneNodeBudget`, `features/scene_budget.cpp`) | `Scene::BeginFrame`'s pending-node drain (`0x6EBC49` -> `0x6E4130`) stops after 512 nodes or 2 ms; the rest stays queued for later frames (up to 1.5 s). The drain runs each node's `vfunc+0x48` update and its bounds / spatial insert. Apex guards node lifetime (destructor, `AddNode`, holder teardown hooks) | strongest [inferred]: nodes stay in the render path with their update not yet run, which is a state the game never has after `BeginFrame` (it always drains everything). Their own notes say the guarantee for recorded nodes rests partly on an inferred claim (no other `SetOwner(0)` caller) |
| Lot Lighting While Moving (`LotLightingMotion`) | scales the lot lighting budget (`0xADB95D` -> `0xADB120`), and a streaming lot's build slice (`0xAEA680`) drops from 20 ms to 6 ms | possible [inferred]: lots stay half built over more frames while the camera passes over them |
| Wall Shading While Moving | wall AO step `0x68B810` returns early | weak: lighting data only, no draw object lifetime |
| Faster Game File Lookups / Remember Missing Files (`ResourceLookupCache`) | answers `ResourceMgr::FindProvider` from a table | weak: re-checked per answer; a wrong answer would give wrong data, not a NULL sub-object mid-draw. 18.37's NULL comes from a resource getter (`0x6DB810`), so it stays on the list |
| Rig tracker (on the stack) | none (pass-through, §2) | none |

Other modules present in every run: S3SS 1.6.3 (`Mimalloc`, `LotStreamingOptimizations`, `GCFinalizeThrottle`, `RefPackDecompressor` on) and S3PP [verified `S3SS.toml`, runner summary]. They are present in the "Apex alone" run too, so that run separates ts3native from Apex, not Apex from S3SS. Mimalloc turns a stale read into garbage or an unmapped page sooner than EA's heap would (docs/67 §5.3) [inferred].

## 5. Next steps

1. Read the running "Apex alone" result (ts3native parked, same job). A crash with the same signature = Apex side confirmed (ours ruled out by test, not only by code); no crash in 2-3 loads = interaction, then rerun with ts3native and Apex `SceneNodeBudget` off.
2. One-switch runs with ts3native parked, the same job and save, 2 loads each: Apex `SceneNodeBudget` off; then `LotLightingMotion` off. Five crashes in six loads so far means 2 clean loads per arm already say a lot (if the rate holds, 2 clean loads by chance has a probability of about 3%).
3. If 1 confirms Apex: send the issue below. Effort: reading the result ~10 min; each arm 2 loads x ~8 min plus restarts (~25 min); issue text is ready.

## 6. Draft issue for the Apex Radiance repo (not sent)

Title: Main-thread draw crashes (NULL model / shader binding / effect instance) during a camera pan over streaming lots, v2.15.3

Body:

> **Build:** Apex Radiance 2.15.3 (the release asi), TS3 Steam 1.67.2, S3SS 1.6.3 (Mimalloc, LotStreamingOptimizations on), S3PP. Apex settings at defaults except `[patches.FileListCache] enabled = false` in one of the runs.
>
> **Repro:** load a town save, then pan the camera over 8 lots (15 passes of 40 s) while they stream in. 5 crashes in 6 loads, all ACCESS_VIOLATION on the main thread in `Renderer_DrawMainRenderSets 0x6F0DB0`, minutes into the pan (one run: about 4 minutes).
>
> **Fault sites (TS3W.exe):**
> - `0x68EEF0` reads `[this+0xC0]` with `this = 0x20`, called from the SceneModel part draw `0x6F6250` (`0x6F6B5B`); the stack has `ApexRadiance.asi+0x292BE4` (RigTracker `ModelDrawHook`) as `0x6F6250`'s caller.
> - `0x6C93D0` reads `[0+0x44]`, called at `0x6FA2DB` in `0x6FA0B0` after `0x6DB810` (resource of member `+0x210`) returned 0.
> - `0x71D56E` writes `[0+0x2AC]` (twice): Swarm effect list draw `0x71D440`, render entry's instance `[entry+4]` is 0.
> - `0x68FDB4` reads `[0xFFFFFFFF+0x10]`: `0x68FD80` on a shader binding whose table `[this+0x50]` holds `0xFFFFFFFF`, reached from `0x6F6250` -> material draw `0x6F4D40` -> `0x6DAC50`; the stack has `ApexRadiance.asi+0x292BE4` again.
>
> **What we checked:** the RigTracker frame is a pass-through (same `this`, same arguments) and is live in 2 of the 5 crashes; in the other 3 its address is only stack residue. Our own plugin hooks nothing in the renderer, scene graph, effects or materials. The faults look like objects drawn while their scene node or lot is half built or half torn down, which made us look at Spread New Objects Over Frames (the deferred pending-node drain while the camera moves) and Lot Lighting While Moving (the 6 ms lot build slice). We have not proven either one.
>
> **Questions:** can a node that `SceneNodeBudget` leaves queued be culled into a render set and drawn before its `vfunc+0x48` update runs, and is that state safe for models whose LOD or material changed? Does the shortened streaming-lot build slice leave lots drawable in between?
>
> We can run builds with single features turned off on the same save if that helps.

(Before sending: add the "Apex alone" result and the one-switch results from §5, and attach only the five fault lines above, not the EA reports: those carry the machine and user name.)

## 7. Ledger

Rows I-186-1-1 .. I-186-1-6 in docs/51 §322.

## 8. Crash-hunt build: `[CrashForensics] DrawGuards=1 OurEvents=1` (ts3native 0.36.44, counters v115)

Goal: name the culprit in the crashing run itself, instead of bisecting features. Built, selftests pass, not run in game. Build folder `native/ts3native/out-drawfx/` (`ts3native.asi` + `ts3native.ini` = the release ini `out-rel015/ts3native.ini` plus a `[CrashForensics]` section `Enabled=1 DrawGuards=1 OurEvents=1`; `Guards` and `HeapCheck` keep their default 1, so the docs/157 §11.7 guards at `0x5EE1E0` / `0x7B0A00` ride along).

### 8.1 Draw guards (check only)

Each guard sits right before the instruction that faulted, not on a function entry: Apex Detours the entry of `0x6F6250` and retargets the call `0x6F68C5` (docs/68, `apex-sites.csv` `0x6F6250` C0), so we use call sites inside the draw functions [verified capstone, Steam 1.67]:

| # | Site | What is checked | Crash it matches |
|---|---|---|---|
| 0 model | call `0x6F6B5B` -> `0x68EEF0` (retarget) | `this` (ecx) in `[0x10000, 0xFFFF0000)`; parent = `0x6F6250`'s model (ebx) | 18.35 (`this = 0x20`) |
| 1 resource | call `0x6FA2DB` -> `0x6C93D0` (retarget) | the resource `0x6DB810` returned for member `+0x210` (ecx); parent = `0x6FA0B0`'s object (edi) | 18.37 (`0`) |
| 2 effect | `0x71D562` 9-byte `jmp` (the two moved instructions run in the stub) | the entry's effect instance `[edi+4]` (eax); parent = render entry (edi), list = esi | 18.40, 18.45 (`0`) |
| 3 binding | call `0x68FDA4` -> `0x68E8F0` (retarget) | the binding table `[edi+0x50]` (`>= 0xFFFF0000` or `1..0xFFFF` = bad) and count `[edi+0x54]` (`> 0x100000` = bad, an inferred bound); parent = binding (edi) | 19.26 (table `0xFFFFFFFF`) |

`0x68E8F0(key, table, count)` returns the table itself for key 0 with a non-zero count [verified disassembly], which is how 19.26 read `[0xFFFFFFFF+0x10]`. No entry check at the material draw `0x6F4D40`: guard 3 sits deeper on the same path and sees the binding itself.

Good path: 2-4 compares and a `jmp`, no counter, no store: ~1-2 ns per call [inferred]. With ~50k binding updates per frame at 30 fps that is <= ~2 ms/s on the main thread, likely much less [inferred, not measured]. Use it for crash hunting, not for timing runs (`tool-costs.json` `CrashForensicsDraw`).

### 8.2 Our-events ring

`crashev.h`: lock-free, 8192 entries {seq, a, x, y, thread, tag, job running, QPC}, ~30-60 ns per event, nothing logged per event. What goes in (a / x / y per tag are listed in `kCeTag`):

- `destroy-in` / `destroy-run` / `destroy-out`: `ObjectService_DestroyById 0x939420` through our `[RouteGate]` stub: object pointer (looked up on the sim thread with the game's `FindByIdAddRef 0x9395A0` and released at once, as `P5cPark` does), id, job wait in us; `destroy-out` when DestroyById returns (needs `Enforce=1`, a release frame bit `RG_REL_CE`)
- `rc-hold` / `rc-rel`: RefcountGuard keeping and giving back `+0x918` query releases
- `fp-queue` / `fp-apply`: design D / U / phase 2 / private remove records queued and applied (object pointer at defer time, id, kind, applied, job running)
- `disc-destroy`: Discourage DestroyApply before a destroy; `lotrm-flush`: LotRemoveGuard flushing a pending remove
- `decompress`: every RefpackHook output (destination, bytes, capacity); resource keys are not known at that call
- `save`: SaveWrite backup job start / end / move and the flush worker start / end
- `job-start` / `job-end`: the route worker's `+0x918` hold (handle, kind, lock; job us)
- `draw-bad`: a guard hit (never matched as an owner)

Not recorded: GC heap growth (`[GC]` only patches three immediates in Mono's heap sizing; no code of ours runs when it grows).

### 8.3 What the log shows

Install (start-up): `crash forensics: docs/186 §8: our-events ring on (8192 events), draw guards model on resource on effect on binding on`, plus `OK   crash forensics draw guard ...` per site. A `SKIP ...: call at 0x... is not a call to 0x...` means another module already patched that call; the other guards still install.

Guard hit (first 8 per site, before the game uses the pointer):

```
crash forensics: DRAW BAD at <site>: pointer 0x..., <parent> 0x... vtable 0x... (TS3W .rdata | NOT a TS3W vtable), thread T, ebp, esi; <parent> words: <16-20 dwords>
crash forensics:   member +0x210 words / effects list ... entry index N / context ... key ..., table count N   (site specific)
crash forensics:   pointer in P5 ring: ...        (docs/157 §11.7 ring: our P5 EA news / frees)
crash forensics:   pointer in ours: <tag> a 0x... (+off) x y, N ms ago, thread T, job running|idle, seq S | not in our-events ring
crash forensics:   <parent> in P5 ring: ... / <parent> in ours: ...
crash forensics:   stack code words: 0x6F6B60[+0x0] ... ApexRadiance.asi+0x292BE4[+0x..] ...
```

Then the game runs on and faults as before; the access violation then gives the docs/157 `DUMP` lines and, with `OurEvents=1`:

```
crash forensics: ours: <register|fault address> 0x...: <ring entry that covers it>      (only registers inside a ring span)
crash forensics: ours: route job RUNNING|idle (handle, lock), draw guard hits a/b/c/d, N events recorded
crash forensics: ours: <tag> (newest first: seq a x y thread job age-ms)   + up to 64 lines per tag
```

Reading it: the culprit is ours if the bad pointer or its parent lies in a `destroy-out` / `fp-apply` / `decompress` span written shortly before (ms), or if every guard hit comes with `job RUNNING` or right after a `job-end`. No ring match, parents with valid TS3W vtables, and Apex's `ModelDrawHook` among the stack code words point back to Apex or the game. Limits: object ids, lot ids and scene nodes are not decoded (the parent's raw words are logged for a later decode); a `destroy-*` span is a fixed 0x400 bytes [inferred object size]; stack code words include residue and data that happens to fall in `.text`.

Tests: `TestCrashForensicsDraw` (`crashfx-test.h`) runs every guard on dummies (bad and good pointers, the effect stub's moved stores, cdecl arguments), the ring's wraparound and spans, and the dump on a fake access violation. Effort so far ~1.5 h; one game run per load (same SV pan job as §1).
