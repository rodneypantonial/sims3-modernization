# 290. Generational GC for the game's Mono 1.2.3 / Boehm 6.6

Started 2026-11-18. Static only so far: no build, no game run. Sections 1-3 (GC internals, today's incremental mode, design options) are written by phase P0a; this file was opened by phase P0b with section 4. Switch for everything built from here: `[GC] Generational` (ts3native.ini, default 0).

## 4. Write barrier census (P0b, 2026-11-18, static, ledger docs/51 §521)

Question: where does anything store a managed object reference into memory the collector treats as heap, so that a minor collection needs to hear about the store? Steam 1.67 addresses; EA 1.69 goes through `TS3A` as usual.

### 4.1 Summary

- The census does not start from zero. `[AutShadow] Satb` (docs/206 §7, docs/212, docs/220, docs/507 c) already puts a software barrier on every interpreter store, on the compiled stores, on the runtime's store helper and on 45 runtime icalls. Its coverage list is the baseline here. Satb logs every store; a GC barrier needs only **reference** stores, which is a subset, so every Satb hook point is a valid barrier hook point.
- What Satb cannot give a collector: Satb may *stop the worker* when it meets a writer of unknown size. A collector has no such exit. A store it misses frees a live object.
- **A software-only barrier cannot be proven complete in this binary** [verified facts below, conclusion inferred]. The runtime has exactly one barrier-shaped helper (`0xE69820`, 80 call sites); every other native reference store is a plain `mov` or a block copy: 154 `memcpy` call sites in the Mono runtime range, 296 EA binder bodies that write fields of managed objects, the GC handle table, `Hashtable.Rehash`, the StringBuilder bodies.
- **The OS write watch is complete by construction** [verified that it is on: docs/57 §6, heap sections are allocated with `MEM_WRITE_WATCH` at `0xD70906`, read at `GC_gww_dirty_init` `0xE4EFB0`]. It sees every user-mode store from every thread, whoever made it.
- Recommendation: the remembered set is **write watch, always** (page granularity). Software card marks on the hot paths (interpreter, compiled code, the runtime helper, array copy) are built as a second source and at first used only to *measure* and to *verify* (§4.8). Card marks replace the page scan only for pages that a later phase can prove no unknown writer touched; until then the card table is the union of both sources, which is as safe as write watch alone.

### 4.2 What needs a barrier and what does not

A minor collection in a non-moving, sticky-mark-bit design (design B of the handoff; Boehm's own partial collection works this way) traces from the roots plus every *marked* (old) object that was written since the last collection. Consequences for the census:

| Store target | Barrier needed | Why | Tag |
|---|---|---|---|
| field / element / static slot of a marked (old) heap object, value is a reference | **yes** | the only place an old-to-young pointer can appear | design |
| any slot of an object allocated since the last collection (unmarked) | no | young objects are traced in full when reached | design |
| scalar store (int, float, char) | no | cannot create a reference; note that write watch cannot tell it from a reference store | design |
| null store, `initobj`, `initblk`, `Array.Clear` | no | removes a reference; never creates one | design |
| interpreter frame arena chunks (locals, arguments, evaluation stack) | no barrier; **scan as roots at every minor** | chunks are GC objects (`0xD718A0`, typed, 2 KB), written by every `stloc`; they hold raw references | [verified] docs/57 §1; root treatment [design] |
| the value-type stack and native stacks | no | already scanned conservatively as stacks | docs/542 §3 |
| `GC_malloc_uncollectable` cells (EA host: call records, arena list nodes, task container `0xD7E560`, 9 allocation sites, docs/542 §2) | no barrier; roots | uncollectable blocks are pushed in full at every collection, partial or full | [inferred] from Boehm 6.6 mark states; P0a to confirm in the disassembly |
| `GC_add_roots` ranges, ts3native / exe `.data` | no | static roots, always scanned | docs/120 §2 |
| static fields | **yes** | static data comes from `0xE697D0` (typed or plain `GC_malloc`, collectable, reached through the vtable `+0xC`); it is heap, not a root range. Pointer-free statics sit in the domain mempool and never hold references | [verified] `0xE697D0` body; docs/206 §7.1 |
| thread / context statics (`0xEBAB30`) | **yes** (same allocation helper, callers `0xEBA988`, `0xEBA9AF`) | [verified] callers |
| strong and pinned GC handle slots | **yes** | the slot array is `0xE697D0(size, 0)` = collectable `GC_malloc` memory (`0xE7879D`, grown at `0xE788EF` with a block copy at `0xE78903`) | [verified] |
| weak GC handle slots, disappearing links | no | hidden pointers, not traced; cleared by the collector | [inferred], P0a |

The danger case for any "this object is fresh, skip the barrier" argument: native code that allocates a container, then in a loop allocates an element and stores it. A collection inside the loop marks the container; every later store is an old-to-young store through a plain `mov`. The runtime's reflection and string-split icalls have this shape. Write watch catches it. A card-only barrier needs a hook in each such loop.

### 4.3 Group 1: the interpreter (mint), dispatch table `0xE59880`

All 37 store opcodes (26 handlers) are in `docs/data/satb-handlers.csv` with operands and sizes [verified there]. The reference-capable subset:

| Opcode(s) | Handler | Stores | Heat | Barrier | Risk |
|---|---|---|---|---|---|
| `stfld.o` / `stfld.p` 0x61 / 0x62 | `0xE56BE7` | one reference into `obj + offset` | hot | table swap stub: mark the card of the destination, then the game's handler | low: same mechanism as Satb |
| `stind.i4` / `stind.ref` 0x93 / 0x98 | `0xE559A7` (shared) | 4 bytes at an address; target may be heap, static, arena or native | hot | stub marks whenever the address is in a heap section; an `int` store marks too (harmless) | low |
| `stind.i` 0x95 | `0xE559EB` | pointer-sized store | warm | as above | low |
| `stelem.ref` 0x11A, `stelem.i` 0x113 | `0xE574DA`, cases `0xE5759A` / `0xE5750D` | array element | hot | stub: card of `arr + 0x10 + idx * 4` (or of the array header for a coarse mark) | low |
| `stsfld` 0x6A | `0xE56F52` | static slot, typed through `0xE52350` | warm | stub resolves the address as Satb's `SatbStaticAddr` does, or hook `0xE52350` (below) | medium: class init can run inside |
| `stfld.vt` 0x63, `stsfld.vt` 0x6B, `stobj.vt` 0x100, `stelem.any.vt` 0x112, `strmfld.vt` 0x65 | `0xE56C0A`, `0xE56FEC`, `0xE57089`, `0xE575CF`, `0xE56CA9` | a value type copied into the heap (block copy `0xF7E8A6`); may contain references | warm | stub marks every card of the destination range; no need to know the layout | low |
| `stobj` 0xFF, `strmfld` 0x64 | `0xE570C8`, `0xE56C43` | typed store through `0xE52350` | cold | range mark | low |
| `cpblk` 0x101 | `0xE58A17` | raw block | cold (unsafe code) | range mark | low |
| `initobj` 0xF5, `initblk` 0x102 | `0xE589F7`, `0xE58A49` | zeros or bytes | - | none needed | - |
| `ldelema` 0x110, `ldflda`, `ldsflda`, `ldloca` | `0xE57340` and others | no store; the address is written later by `stind` / `stobj` / `cpblk` or handed to native code | - | covered at the store; an address handed to a native body is §4.6 | - |
| `stloc*`, `starg*`, `stinarg*`, the four store superinstructions 0x1B7, 0x1BC, 0x1BF, 0x1C0 | - | frame arena only | very hot | none: arena chunks are roots (§4.2) | - |
| `localloc` | - | memory from the frame arena / value-type stack | - | none (root memory) [inferred, not read] | - |

Typed stores inside the interpreter that are not opcode handlers [verified call sites of `stackval_to_data` `0xE52350`, 9 callers]: array `Set` of the runtime-implemented array methods (`0xE53950`, called from `0xE53DF7`; **not** in Satb's opcode list), the result copy of the invoke entry `0xE59FD0` (`0xE5A583`), `stsfld` (`0xE56FC2`, `0xE56FDF`, `0xE57070`), `strmfld`, `stobj`, one site at `0xE5725E`, and EA's static setter (`0xD89C50`). One detour on `0xE52350` (destination is its second argument) covers all nine [inferred: argument order from the call sites read].

The interpreter also has 20 direct block-copy call sites (`0xE5228D` ... `0xE59252`). Those inside `0xE521A0` / `0xE52350` are the typed load / store helpers; the rest are loads onto the value-type stack and the store handlers above [inferred from Satb's handler table; the load-side sites were not re-read one by one].

How a stub goes in: Satb's `SatbSwap` / `kSatbOps` (satb.cpp) already swaps exactly these table entries and proves at install that each entry is the game's handler. A GC barrier is on for the whole session, not for a span, so its stubs must be the bottom layer and Satb, `mintcall`, `MonoJit` and `MintDivGuard` must accept them as "the game's handler" (they compare table entries at install today; docs/68).

### 4.4 Group 2: compiled code (`[MonoJit]`, monojit.cpp)

[verified, monojit.cpp + docs/507 c] The compiler emits heap stores only for `stfld.*` and `stind.*` plus the value-type copies and its inlined `Array.FastCopy`; every one of them already calls the emitter helper `satb(width, base, disp, bytes)` (11 sites, monojit.cpp lines 1515-1806, and `JitSatbStore` at line 825 for the array copy). Every other store opcode exits through the **live** jump table (line 712), so a table stub of §4.3 runs for it. `stloc` / `starg` / `stinarg` write the frame arena.

Barrier: extend the same emitter with an inline card mark (address in a scratch register, shift, one byte store; about 12 bytes, no call) at the sites whose value is a reference or a value type. Heat: hot. Risk: low; the sites are enumerated by one helper. The fused and paired handlers (`mintfuse.cpp`, `mintpairs.cpp`, `mintcall.cpp`) must be checked for stores that bypass the table [not read in this phase].

### 4.5 Group 3: Mono runtime C code

| Site | What it stores | Heat | Barrier | Risk | Tag |
|---|---|---|---|---|---|
| `0xE69820`, the field / array-element reference store helper (stores its third argument through its second) | one reference; 80 direct callers: 78 in the runtime (`0xE650FF` ... `0xEB9D80`: reflection objects, custom attributes, delegates, exceptions, string arrays) and EA `0xD760E1`, `0xD79BDA` | warm | one entry detour (Satb has one: prologue check + 8 bytes); mark the card of argument 2 | low | [verified] body and callers |
| no other barrier helper exists: the neighbours `0xE69810`, `0xE69830` are not stores; there is no generic-store or value-copy barrier function | - | - | - | - | [verified] `0xE69780`-`0xE69870` |
| `Array.FastCopy` `0xE7A070` (the body under `Array.Copy`) | element range, block move; reference arrays included | hot (List growth, CopyTo) | icall table `0x10B5838` wrapper (Satb's `SatbRtFastCopy`): mark the destination range when the element class holds references | low | docs/206 §7.2 |
| `Array.SetValueImpl` `0xE793D0`; `Array.SetValue(object, int[])` `0xE79CE0` calls it directly at `0xE79D77`, `0xE79E05` (wrapper bypass) | one element | cold | wrapper + detour the body instead of the table entry | low | docs/212 |
| `Interlocked.CompareExchange` / `Exchange` family `0xEBA190`-`0xEBA3C0` | one reference | cold (not declared by the game's mscorlib, docs/212) | wrapper | low | docs/206 §7.2 |
| `MonoField.SetValueInternal` `0xE7B320` -> `set_value` `0xEA10A0` | field by type, static or instance | cold | wrapper, destination from `SatbFieldDest` | low | docs/206 §10 |
| `MonoMethod.InternalInvoke` `0xE7CDC0`, `Marshal.PtrToStructure` `0xE99A50`, `get_property_info` `0xE7B4D0`, `construct_internal_locale_from_lcid` `0xE874B0` | fields of an existing object or caller array | cold | wrappers exist in Satb (sized) | low | docs/206 §10, §15 |
| GC handle allocation `0xE78780` (callers `0xE79015`-`0xE79051`) | a reference into the handle slot array | cold | detour: mark the slot array | low | [verified] |
| value-type copy into the heap by runtime code (`mono_value_copy`-shaped block copies; part of the 154 `memcpy` sites in `0xE5A800`-`0xEBC000`) | value types with references | unknown | **no single hook point**; write watch | high for card-only | [verified] count, sites not classified |
| boxing `0xEA3140` (76 callers), object clone `0xEA2710`, `Array.Clone` `0xEA3800`, `mono_object_new*`, array and string allocation, delegate construction, class init static stores, string intern | a fresh object | hot | none while the object is unmarked; the container-then-loop case of §4.2 applies to callers that keep filling after another allocation | medium for card-only | [inferred] |
| remoting, P/Invoke marshal wrappers | - | not reachable in this game (docs/212, I-119-13) | none | - | [inferred] |
| finalizer queue, disappearing links | collector-internal tables | - | none; the collector owns them (P0a) | - | [inferred] |
| `String.InternalStrcpy` x4, `Buffer.BlockCopy`, `Marshal.Write*`, `Buffer.SetByte` | characters and bytes | hot | none: pointer-free objects (atomic kind) are never scanned | - | design |

### 4.6 Group 4: EA native code

| Site | What it stores | Heat | Barrier | Risk | Tag |
|---|---|---|---|---|---|
| binder native bodies, 1,085 registrations, one dispatch `0xE525C0` (`docs/data/binder-bodies.csv`): 296 write fields of `this` or of objects reached from arguments, 25 write byref / array arguments, 10 unknown | plain stores. Reference stores among them [inferred from docs/212, docs/220]: `Hashtable.Rehash` `0xDCA870` (new bucket array into an old table), StringBuilder bodies (`_str`, `_cached_str`), `PriorityQueue.Add` / `RemoveAt` / `SetCapacity` `0xE0D450` / `0xE0C640` / `0xE0D290` (`mItems`, 16-byte items), `String.Format` object arrays, XML reader state | hot (the dispatch runs for every bound call) | one detour on `0xE525C0` (Satb row 12 has it): after the body returns, mark `this` (whole object) and every array / byref argument that points into the heap. Coarse but one hook | medium: a body that writes an object reached two loads deep is not marked; 471 bodies have opaque handoffs (docs/220) |
| EA ICs with byref / array parameters, 180 (`satb-ics.h`) | caller memory of unknown size | warm | Satb's guard thunk: mark the argument objects | medium | docs/206 §7.2 |
| EA static helpers: set `0xD89BF0` (through `0xE52350`), address-of `0xD89C60` | a static slot; the address-of result is written later by native code | warm | detour (Satb replaces all three); an address-of marks the slot's card and it stays suspect until the next minor | medium | docs/206 §15 |
| host static setters `0xD79EF0` / `0xD79F50` | 4-byte int / float statics | caller unknown | none: scalars | - | docs/212 row 9 |
| per-tick stores `0xD81D39` / `0xD81D49` (`sSimTickCnt`), `SimClock.ElapsedTime*` `0xE0A6D0` / `0xE0A790`, `Curve.Fx` `0xE0A950` | scalars | hot | none: scalars. They do dirty their pages under write watch every tick | - | docs/212 rows 1, 2, 6 |
| EA uncollectable cells and host maps `+0x1664` / `+0xBE8` | references held by native code | - | none: roots (§4.2) | - | docs/542 §3 |
| native callbacks that fill managed arrays or structs outside the binder and IC paths | unknown | unknown | **not enumerable statically** (indirect calls); write watch | high for card-only | docs/212 limits |

### 4.7 Group 5: block copies of managed memory

`memcpy` `0xF7E8A6` has 768 direct callers in the exe: 20 in the interpreter, 154 in the Mono runtime range, 6 in the EA Mono glue (`0xD70000`-`0xD9B000`), none in the binder-body range (bodies reach it through helpers and cached icall pointers). `memmove` is the import `0xF95684`. `memset` `0xF7E8B8` (630 binder-body sites) never creates a reference. A block copy matters only when the destination is a marked object that is scanned (not atomic) and the bytes contain a young reference: `Array.FastCopy`, the value-type store opcodes, handle table growth and runtime value copies are the known cases; the 154 runtime sites are not classified one by one. Kernel writes (file reads into a `byte[]`) land in atomic objects only [inferred].

### 4.8 Write watch as the remembered set, and the hybrid

| | Write watch (today's dirty bits) | Software card marks |
|---|---|---|
| Completeness | every user-mode store, any thread, any writer; nothing to enumerate | only the hooked paths; §4.5-§4.7 list writers with no hook point |
| Granularity | 4 KB page; any store dirties it, scalars included (tick counters, motive floats, frame arena) | 512 bytes or finer; reference stores only |
| Mutator cost | none in user mode (the kernel takes one soft fault per page per reset) | a few instructions per reference store in a table stub; inline in compiled code |
| Collector cost | one `GetWriteWatch` + reset per collection over all heap sections, then a scan of every marked object on each dirty page | scan of the marked cards only |
| Address space | none | a byte table: 8 MB reserve for 4 GB at 512-byte cards, committed only where the heap is (about 1/512 of the heap) |
| Unknowns | how many pages are dirty per minor in a live game, and what share only scalar stores dirtied: **not measured** | whether any writer is missed: cannot be shown statically |

Hybrid, in steps that never lose a store:

1. **Mode 1, write watch only.** The remembered set is the dirty-page set. This is the correctness baseline and it needs no census.
2. **Mode 2, union + measure.** Card stubs on, and at each minor the card table is OR-ed with the dirty pages (a dirty page marks all its cards). Same safety as mode 1. Counters: dirty pages, card-marked pages, pages dirty with no card (scalar-only or unknown writer). This is the measurement that says whether cards can gain anything.
3. **Verify mode.** For every page that is dirty with no card mark, the scan records whether it found a marked object pointing at an unmarked one that nothing else kept alive. Each hit is a missed barrier, logged with the object's class and field offset. This turns the open rows of §4.5-§4.7 into a measured list.
4. **Mode 3, cards first.** Only after verify mode shows no miss over long runs: pages with no card mark are skipped. Any correctness doubt falls back to mode 2 (handoff rule: exact).

A mix that would *not* be sound: trusting cards on pages where a hooked writer wrote and scanning the rest. Write watch cannot say who wrote, so an unknown native writer on the same page would be lost.

### 4.9 Dependencies and conflicts

- The GC heap's page layer: sections must keep `MEM_WRITE_WATCH`. The allocator around it is Apex Radiance's area since 2026-11-12; a generational mode must not replace it and must check at install that a heap section still answers `GetWriteWatch` (refuse the switch otherwise). `gcgrow.cpp` and Apex's page hooks need the same check [not read here].
- Table stubs share entries with Satb, `mintcall`, `MonoJit` exits and `MintDivGuard`; the detours on `0xE69820`, `0xE525C0`, `0xD89BF0` / `0xD89C60` and the icall table are Satb's today. One owner module with clients is needed, as docs/507 did for the transform entry `0xE643B0`.
- Compiled code runs only on the sim thread; a worker thread that stores references (`[AutShadow]`, P2 threads) needs the same stubs. The card byte store is idempotent, so no lock is needed.

### 4.10 Open questions

1. Uncollectable blocks and typed arena chunks under a partial collection: pushed in full or only when dirty? (P0a, disassembly of the mark state machine.)
2. Dirty pages per minor in a live game, and the scalar-only share (mode 2 counters; needs a game slot).
3. Classification of the 154 runtime `memcpy` sites and of the binder bodies' reference stores from their own code (`binder-bodies.py` knows the store sites; it does not yet say reference or scalar).
4. Stores in `mintfuse` / `mintpairs` / `mintcall` templates that bypass the jump table.
5. Whether `0xE5725E` and `0xE5A583` can target a marked heap object or only stack / fresh memory.
