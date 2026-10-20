# 130. Embedded Mono 1.2.3 runtime: consolidated RE map and gap register

The Mono counterpart of docs/116 (routing go/no-go). It consolidates docs/29, docs/30, docs/56, docs/57, docs/58, docs/118-124, docs/126 and `docs/data/mono-glue-map.csv` into one map of the runtime as it exists in the Steam `TS3W.exe` 1.67 (image base `0x400000`). It adds the static closes made for this note (§8, ledger docs/51 §175). It ends with a ranked gap register for (a) script stutter (interpreter fast paths, docs/29 §2 options b/c) and (b) managed code on a second thread (docs/30, docs/120, M5/M6).

Static only. Raw disassembly of `game-copy/bin/TS3W.exe` (capstone over the PE file, Ghidra function bounds from `game-copy/analysis/functions.csv`), plus the existing sim-thread samples in `probe-out/profile/*simstack*.jsonl` (206 files, 77,426 samples, collected before 2026-10-20). No game run, no build.

Tags in the tables: **verified** = read in the disassembly, a decompile, a host run or a live counter (the source doc is named); **inferred** = Mono 1.2.3 source knowledge or reasoning, not confirmed instruction by instruction; **unknown** = not known, with a gap id in §7. Each component table has a Tag column; §6 counts them.

## Summary

- **The interpreter is now mapped down to the opcode.** `ves_exec_method_with_context` `0xE53EB0` dispatches a 16-bit mint opcode through one jump table at `0xE59880` (449 entries, opcodes `0x000`-`0x1C0`, 394 distinct handlers). The opcode **name table** is in the exe at `0x11949E0` (425 names, `nop` .. `sim_chkyld2`) and the operand-length table at `0x1195088`. The full table (opcode, name, handler address, measured self samples) is `docs/data/mint-opcodes.csv` [verified].
- **EA added 25 opcodes to mint:** the three task intrinsics `sim_sleep` `0x1A6`, `sim_chkyld` `0x1A7`, `sim_chkyld2` `0x1A8` (docs/119), and **22 superinstructions `0x1AB`-`0x1C0`**. These are fixed sequences of 2 to 15 base opcodes (for example `ldthis+ldfld.o`, `ldloc.i4+add1.i4+stloc.i4`, and a 15-opcode `Equals`-shaped body). They are fused at the end of every transform by a peephole pass `0xE5C660` -> matcher `0xD89930` (FNV-1a hash of the opcode window against a 72-byte-per-entry table at `0x108FCD8`). This is EA host code, not upstream Mono [verified]. So docs/29's "superinstructions" idea already exists in a fixed, profile-shaped form.
- **Calls do not recurse in C.** One C activation of `0xE53EB0` holds up to 63 nested interpreted frames in a 63 x `0x130` record array on its own stack (frame `0x4C74` bytes). Depth `state+0x140` past `0x3F` throws `StackOverflowException` ("The maximum stack depth for the interpreter has been exceeded."). `callvirt` has a **per-call-site monomorphic inline cache** (class, runtime method) in the method's data items; a miss calls `0xE51FC0` [verified].
- **Exceptions:** a two-pass search over the frame chain. Typed catch uses `mono_object_isinst`, and finally blocks run from a 64-entry stack per frame record. **Filter clauses abort** (`g_assert_not_reached`). Unhandled exceptions return through `state+0xC`. Native-raised ones `longjmp` to the `setjmp3` in `0xE59FD0` through the thread's `ThreadContext` [verified].
- **Where interpreter time goes** [measured, existing samples]: interpreter self is 25.5% of sim-thread samples. Within it, call/return machinery (callvirt 19.5%, call-common frame push 7.8%, call 6.6%, frame return 5.3%, ret 1.7%, newobj 1.9%) is **~43%**, dispatch 6.3%, field and argument moves most of the rest. Superinstructions take 3.2%. The hottest instruction (`0xE54AEC`, 7.7% of interpreter self) sits right after `callvirt` loads the receiver's vtable: the cost is a **memory stall on the receiver object, not the method lookup**. Lazy compile (`0xE643B0`) never appears in play samples: transform is a load-time cost only.
- **GC, loader and threading:** unchanged from docs/57, docs/58, docs/120 with three corrections folded in: the static image sections are **not** roots (`GC_no_dls` is set unconditionally at `0xE69598`, docs/119 I-119-37, now verified statically for the game too); `0xD790A0` (EA interface-offset layout) always runs **inside** the loader lock (I-118-4 closed); EA's `GeneralAllocator` (eglib `g_malloc`) takes its own critical section, so Mono's `g_malloc` is thread-safe when that lock is configured.
- **Counts** (§6, verified / inferred / unknown): interpreter 63 rows (48 / 7 / 8); GC 25 (19 / 5 / 1); loader, metadata and caches 20 (15 / 3 / 2); threading 14 (11 / 2 / 1); EA modifications 20 (15 / 5 / 0).
- **Top gaps** (§7): (a) which **managed methods** carry the call overhead. The frame to method chain is now known statically (`MonoInvocation+4` = `RuntimeMethod*`, `+8` = `MonoMethod*`), so a managed sampler is one probe build. Then: getter inlining or new superinstructions for the top call sites, the `[IcLockCheck]` run (built, never run), and caches for the static-field helper `0xD89CD0`. (b) For M5: P4 `FrameTls` fails in game because `TlsAlloc` returns indexes >= 64 (fix with TEB expansion slots); then the `arenaRelNonEmpty` rate in game, F1 `0xD8A8E0` private records live, and `[ThreadStatic]` use in allow-listed code.

## 1. Mint interpreter

### 1.1 Entry points

| Address | Name | Role | Tag |
|---|---|---|---|
| `0xE53EB0` | `ves_exec_method_with_context` | main loop; args `(state, ThreadContext)`; C frame `0x4C74` bytes (`_chkstk` `0xF7EE60`); entry `0xE53EB0`-`0xE540AA`, resume path at `0xE53F18` when `state+0x140 != -1` | verified |
| `0xE59FD0` | `interp_mono_invoke_with_state` | run or resume one task state; makes the `ThreadContext` (`GC_malloc(0x18)`, or `alloca` when `state+0x14B`), stores it in TLS `[0x11F4160]`, `setjmp3` at `0xE5A3CE`, frees the state on task end (`0xE52DD0`) | verified (docs/29, docs/57, docs/120) |
| `0xE5A600` | `interp_runtime_invoke` | stack-built state (`+0x14A = +0x14B = 1`), no yield, clears the TLS slot on exit; target of the `mono_runtime_invoke` slot `[0x1195B60]` (`0xEA1090` = `jmp [slot]`) | verified (docs/57, docs/118 D12) |
| `0xE52B60`, `0xE52B90` | runtime-invoke entries | `0xE52B60` <- `0xD83680`; both transform first (`0xE643B0`) and use TLS `[0x11F4160]` | verified (docs/29) |
| `0xE52D70` / `0xE53E80` / `0xE52DD0` | task state alloc / release / free | `GC_malloc(0x150)`; `[0]` method, `[1]` object, `[2]` args, `[4]` exception slot, `+0x140`/`+0x144` = -1, `+0x148` yieldable, `+0x14A` first run | verified (docs/119 §9.5) |
| `0xD7EED0`, `0xD7F000`, `0xD7F210` | `ScriptHost_InvokeDirect_A`, `ScriptHost_RunTask`, `ScriptHost_InvokeDirect_B` | host wrappers; write `host+0xBC8/+0xBD0/+0xBD4` | verified (docs/56 §2) |
| `0xD8A8E0` | `ScriptHost_NativeToManaged` | native body -> managed callee; global call-record list `[0x11EE5A4]`; calls `0xE53EB0` directly | verified (docs/56, docs/122 §12.1) |
| `0xD75FA0` | `ScriptHost_InvokeDelegate` | host delegate call; boxes with `mono_value_box`; writes `host+0xBC8` | verified (docs/56) |
| `0xEA1400` | `mono_runtime_delegate_invoke` | finds `Invoke`, calls through `[0x1195B60]` | verified (docs/118 D12) |
| `0xE5A680` | `mono_interp_init` | TLS key, runtime-method section `0x11F4130`, 4 interpreter ICs, called at `0xD7E60C` in `MonoScriptHost_Init` `0xD7E560` | verified (docs/119 §1.2) |
| `0xE643B0` / `0xE5CA90` | transform / generate code | IL -> mint under `0x11F4174`; result at `MonoMethod+0x14` (RuntimeMethod) | verified (docs/29); 0 play samples inside it (§1.9) |

### 1.2 Dispatch, opcodes, superinstructions

| Item | Finding | Tag |
|---|---|---|
| Register model in `0xE53EB0` | `edi` = mint ip (mirrored at `[ebp-4]`), `esi` = eval stack pointer in 8-byte slots, `[ebp-8]` = current `MonoInvocation`, `[ebp-0x10]` = current `RuntimeMethod`, `[ebp+8]` = task state, `[ebp+0xC]` = `ThreadContext` | verified |
| Dispatch | head `0xE544D5`: `movzx` of the 16-bit opcode at `[edi]`, `cmp 0x1C0`, `ja` -> `0xE596C2`, `jmp [op*4 + 0xE59880]`. One indirect jump per instruction, no threaded code; every handler ends in `jmp 0xE544D5` | verified |
| Jump table | `0xE59880`, `0x1C1` entries, 394 distinct targets (shared handlers for type variants, for example the `mono_icall_*` family `0x199`-`0x1A1` -> `0xE57F6F`) | verified |
| Name table | `0x11949E0`: 425 `char*` (`0x000` `nop` .. `0x1A8` `sim_chkyld2`, then an empty string); used by the dumper `0xE5A7C0` (only caller: transform debug output at `0xE63BC8`) | verified |
| Operand lengths | byte table `0x1195088` (`mono_interp_oplen` shape: 1 for `nop`, 3 for `dup.vt`, ...) | verified (table read; full semantics inferred from mint) |
| Unimplemented | `0x1A9`, `0x1AA` and out-of-range -> `0xE596C2` ("Unimplemented opcode: %04x %s at 0x%x") | verified |
| EA task opcodes | `0x1A6` `sim_sleep` `0xE5939C`, `0x1A7` `sim_chkyld` `0xE544EE`, `0x1A8` `sim_chkyld2` `0xE5451A`; emitted by transform `0xE5DD1C` for `Simulator.Sleep`/`CheckYieldingContext` when the class cached at `[0x1220F34]` matches | verified (docs/119 §11.2) |
| **EA superinstructions** | `0x1AB`-`0x1C0` (22). Descriptor table `0x108FCD8`, 72 bytes per entry (`u32` hash, `u16` count, `u16` base opcodes), entry 0 empty. Matcher `0xD89930(window, count, &out)`: FNV-1a (`0x811C9DC5`, through `0x4FA560`) over the window bytes, compare hash, count and bytes, write `0x1AA + index`. Called only from the peephole pass `0xE5C660` (`0xE5C8CA`), itself called once per method at the end of generate-code (`0xE63C2F`). Sequences in `docs/data/mint-opcodes.csv` | verified |
| Second-level jump tables | `0xE59F84` (from `0xE57400`) and `0xE59FB0` (from `0xE57506`, 8 entries keyed by `op - 0x113`) | unknown (G-I8) |

### 1.3 Frame layout

| Structure | Layout | Tag |
|---|---|---|
| Frame record array | `ebp-0x4C74`, record stride `0x130`, index = `state+0x140` (depth), limit `0x3F` (`0xE56290`) | verified |
| Frame record (`0x130`) | `+0x00` -> `MonoInvocation` (one `alloca(0x28)` per slot, reused, `0xE56311`), `+0x04` saved ip, `+0x08` saved sp, `+0x0C` saved `[ebp-0xC]`, `+0x10` saved `[ebp-0x14]`, `+0x14` flag copied from `[ebp-0x28]` at push, non-zero sends the return to `0xE561B0` (`0xE5447C`; which call kinds set it unknown), `+0x28`..`+0x127` finally-target stack (64 entries), `+0x128` its depth, `+0x12C` pending clause | verified (fields); `+0x18`-`+0x24` unknown |
| `MonoInvocation` (`0x28`) | `+0x00` parent, `+0x04` `RuntimeMethod*`, `+0x08` return-value slot, `+0x0C` `this`, `+0x10` arena base (args, locals, eval stack), `+0x14` stack args, `+0x18` eval stack base, `+0x1C` saved ip (throw site), `+0x20` pending exception, `+0x24` current clause | verified (`0xE56330`-`0xE56409`, `0xE59449`, `0xE540AB`) |
| Task state (`0x150`) | `+0x00` method, `+0x04` object, `+0x08` args, `+0x0C` unhandled exception out, `+0x10` exception slot (non-zero = caller catches), `+0x20` boxed return value, `+0x30` outer `MonoInvocation` template (10 dwords copied at entry), `+0x13C` arena chain, `+0x140` depth / resume point (-1 = fresh), `+0x144` max depth, `+0x148` yieldable, `+0x149` yield return, `+0x14A` first run, `+0x14B` stack-allocated | verified (docs/18, docs/57, docs/119 §9.5, this note) |
| `ThreadContext` (`0x18`) | `+0x08` current frame, `+0x0C` exception, `+0x10` `jmp_buf*`, `+0x14` byte flag tested on unwind (`0xE592EC`), `+0x15` byte cleared around transform (`0xE56380`/`0xE56395`) | verified offsets; roles of `+0x14`/`+0x15` inferred |
| `RuntimeMethod` (`0x48`) | `+0x00` mint code start, `+0x08` `MonoMethod*`, `+0x10` native thunk (`tramp.c`), `+0x14` data items, `+0x18` clause array (`0x18` bytes each), `+0x24`/`+0x28`/`+0x2C` EA native body (init, body, one-shot; binder `0xD9A7B0`), `+0x38` arena bytes per frame, `+0x3E` / `+0x34` / `+0x36` sizes of three consecutive areas in it (the eval stack starts at base + `+0x3E`; `[ebp-0xC]` and `[ebp-0x14]` point after the next two), `+0x3C` bytes cleared when `+0x44 & 0x800`, `+0x40` param count, `+0x41` clause count, `+0x44` flags (`0x100` no transform, `0x200` has this, `0x800` init locals) | verified offsets (this note, docs/104, docs/119 §9.4); area roles inferred |
| Arena | chunks of `0x7FC` from pool `[0x11EE508]`; chunk `+0` top, `+4` end, `+8` previous; inline bump `0xE563B2`, inline pop `0xE54437`/`0xE59800`, slow paths `0xD71900`/`0xD71A20`/`0xD71B70` | verified (docs/120 §9.1) |
| Frame to method (sampler) | `MonoInvocation+4` -> `RuntimeMethod`, `+8` -> `MonoMethod`. Closes docs/04's open `/rmname` item: `frame[1]` is the runtime method, not a `MonoMethod+0x10` match | verified (code); live use unknown (G-I1) |

### 1.4 Call and return

| Path | Finding | Tag |
|---|---|---|
| `call` `0xEA` / `con.call` | `0xE5493E`: callee `RuntimeMethod` from data item, pops args (`+0x40`), `this` when `+0x44 & 0x200`, transparent-proxy check against `mono_defaults+0x80` (`0x1220EC0`), then the common path | verified; `+0x80` = transparent proxy inferred |
| `callvirt` `0xEC` | `0xE549EB`: data item pair `[class, RuntimeMethod]` = **monomorphic inline cache**; hit when `obj->vtable->klass == cached` (`0xE54AF9`), miss -> `0xE51FC0` (virtual lookup incl. proxy) and overwrite the pair (`0xE54B1D`); value-type receiver test `klass+0x14 & 8` | verified |
| Common push `0xE56287` | save caller into the record, depth++, `alloca` `MonoInvocation` on first use of the slot, transform on first call (`0xE643B0`, exception -> `+0x20`), arena bump or `0xD71900`, init locals (`+0x44 & 0x800`) | verified |
| EA native bodies | `RuntimeMethod+0x24 != 0` -> `0xE5925F` -> `0xE525C0` (calls the bound body); 1,085 bodies (docs/122 §12.1) | verified |
| ICs and P/Invoke | `callint` `0xF2` -> `0xD70AC0` (`jmp 0xE52630`): stackval marshal `0xE521A0`, thunk `RuntimeMethod+0x10`, interruption checkpoint `0xEBB480`; `calli.nat` `0xF0` `0xE5488A`; `mono_icall_*` -> `0xE52E70` | verified |
| Return | `ret`/`ret.void`/`ret.vt` -> `0xE543C7`: depth--, restore caller, arena pop (inline or `0xD71A20`), exception propagate (`+0x20` -> `0xE592E3`), copy return value, yield check `state+0x149` -> `0xE53620` (frame save) -> exit B `0xE59860`; depth 0 -> exit A `0xE597DE` | verified |
| Depth overflow | `0xE59414`: `StackOverflowException` (`0xE777E0`) with the text "The maximum stack depth for the interpreter has been exceeded." | verified |
| Why 63 frames per activation | upstream mint recursed in C per call [inferred]; a flat record array lets a yield save all frames of a task at once (`0xE53620`) | inferred |

### 1.5 Exceptions

| Step | Finding | Tag |
|---|---|---|
| Throw | `throw` `0xE59449`: exception -> `MonoInvocation+0x20`, ip -> `+0x1C`, `0xE53910` (stack-trace record; calls `0xE529A0`, which knows the string `superop`), then search `0xE540AB`. Runtime faults use `exception.c` builders (`0xE770E0` `NullReferenceException`, `0xE772A0`, `0xE77300`, `0xE777E0`) | verified |
| Pass 1 | walk `MonoInvocation+0` parents; skip methods with `flags & 0x2000` or `iflags & 0x1003` (pinvoke, internal call, runtime); clauses at `RuntimeMethod+0x18`, count `+0x41`, `0x18` bytes (`+0` kind, `+4` try offset, `+8` try length, `+0x14` class); typed catch by `mono_object_isinst` `0xEA3820` | verified |
| Filter clauses | kind 1 hits `g_assert_not_reached` (`interp.c` line `0x1C13`): a filter aborts the game. C# 2.0 never emits filters; a VB or IL-patched mod would | verified (code); mod exposure unknown |
| Pass 2 | `0xE54198`: per frame, finally/fault targets onto the record's 64-entry stack (assert `finallyIPdepth < FINALLYSTACKSIZE`), `leave` `0xE59315` and `endfinally` `0xE57E9E` drain it | verified |
| Debugger hook | `[0x11F4154]` non-zero skips the search | verified (flag); writer unknown, init-time |
| Unhandled | no handler and `state+0x10 == 0` -> `0xE597D2`: exception -> `state+0xC`, every frame's arena released, exit A | verified |
| Native raise | `0xE53740` (from `mono_raise_exception` `0xEA18F0`): TLS context -> exception at `ctx+0xC`, `longjmp(ctx+0x10)`; target `setjmp3` in `0xE59FD0` (`0xE5A3CE`), second `longjmp` `0xE5A52C` | verified (docs/120 §3.1) |
| Arena after an exception | a task that ends by exception leaves frames on its chain; EA frees the state twice (`0xE52DD0` twice) -> pool duplicate | verified (docs/120 §9.1) |

### 1.6 Tasks and yields

| Item | Finding | Tag |
|---|---|---|
| May-yield test | `0xE53550(state, frames)`: `+0x148` set and no `.ctor`/`.cctor` frame up to the resume depth | verified (docs/119) |
| Yield | `sim_sleep` -> `0xD70820(ticks)` -> `[0x11EE514]` vtable `+0x20` = `0xD77B20` (sleep map `host+0x1728`) -> `0xD70F60` sets `+0x149` on the running state | verified (docs/119 §9.5) |
| Frame save | `0xE53620(state, records, method)` on the return path when `+0x149` is set: copies the live records into `GC_malloc_uncollectable(0x2C)` cells (`0xD714B0`) | verified (calls); cell layout unknown |
| Resume | `state+0x140 != -1` -> `0xE53F18` rebuilds the record array from the saved cells | verified (branch); details unknown |
| Assert `pState->yieldReturn` | yield inside a native-to-managed call aborts (`interp.c:3595`, docs/18) | verified |

### 1.7 Per-thread and shared interpreter state

| State | Per thread? | Tag |
|---|---|---|
| TLS `[0x11F4160]` `ThreadContext` | yes (TLS) | verified (docs/56) |
| `[0x11F4170]` current state, `[0x11F416C]` record-array base | **global**; 9 reference sites; P4 moves them to TLS | verified (docs/30 §4, docs/120 §3.2) |
| `host+0xBC8/+0xBD0/+0xBD4`, call records `[0x11EE5A4]`/`[0x11944C8]`/`[0x11944CC]`, IC nesting `[0x11F2D84]`, pair `[0x11F4158]` | global host state; worker rules or F1 (`N2mPrivate`) | verified (docs/56, docs/120 §9.4) |
| Arena pool `[0x11EE508]`/`[0x11EE504]` | global, unlocked (P3-locked in M5) | verified (docs/57 §3.2) |
| Thunk hash `[0x11F4128]` | global, unlocked; filled once per signature | verified (docs/58) |
| Runtime-method hash `[0x11F4168]` | locked `0x11F4130` | verified (docs/58) |
| Init flags `[0x11F4148]`, `[0x11F414C]` (yield disabled), `[0x11F4154]` (debugger) | read-only in play | verified reads; writers inferred init-time |

### 1.8 Interpreter <-> native transitions

| Transition | Path | Tag |
|---|---|---|
| EA ICs | provider `{function, name}` tables -> `mono_add_internal_call` `0xE82550` -> `icall_hash` `[0x11F436C]`; managed side is `DllImport`, resolved by `mono_lookup_pinvoke_call` `0xE84D60`; 1,758 bindings | verified (docs/119 §1.2, I-119-13) |
| Native-call thunks | `tramp_create_thunk` `0xE51400` (only runtime code generation), cached at `RuntimeMethod+0x10` | verified (docs/58) |
| EA native method bodies | binder `0xD9A7B0` (FNV-1 of `<ret> <Class>:<Method>(<args>)`), table from `0xE3E570` (1,085) | verified (docs/119 §9.4, docs/122 §12.1) |
| IC transition with callback | `0xDA7FB0` -> `0xDA5970` -> callback `[0x11EE6CC]` (bound at `0xDA594E`) -> loader lock inside | verified (docs/29 §5.1); callback identity unknown (G-I3) |
| Native -> managed | `0xD8A8E0` (direct `0xE53EB0`), runtime invoke `0xE5A600`, task run `0xE59FD0`, delegate `0xD75FA0`/`0xEA1400` | verified (docs/56 I-56-5: sim thread only today) |
| Delegates in managed code | `Delegate::CreateDelegate_internal` is an interpreter IC (`mono_interp_init`); invoke of a delegate is a runtime-implemented method (`callrun` `0xF3` `0xE591ED`) | verified (registration, handler); invoke internals inferred |
| Exceptions out of ICs | `0xE52630` checks for a pending exception after the native call; raise from inside an IC is the `longjmp` of §1.5 | verified (docs/119 I-119-27) |

### 1.9 Measured cost split (existing samples)

Method: leaf-most TS3W frame of each sample (as docs/29 §5); an interpreter PC is attributed to the handler whose start is the nearest one below it, with six shared blocks split out (exception search, frame return, dispatch, call common, exit A/B). Handler regions are contiguous in the exe, so out-of-line code inside a region counts for that region. 206 files, 77,426 samples; 19,712 (25.5%) have their leaf in `0xE53EB0` [measured].

| Region | Share of interpreter self | Share of all samples |
|---|---|---|
| `callvirt` `0xE549EB` | 19.5% | 4.95% |
| call common (push, arena, transform) `0xE56287` | 7.8% | 1.98% |
| `call` `0xE5493E` | 6.6% | 1.67% |
| dispatch `0xE544D5` | 6.3% | 1.60% |
| frame return `0xE543C7` | 5.3% | 1.35% |
| `ldfld.i4/.o/.p` `0xE5672C` | 4.9% | 1.25% |
| `stinarg.i4/.o/.p` `0xE586CF` | 3.9% | 1.00% |
| `isinst` `0xE56502` | 3.2% | 0.82% |
| `ldthis` `0xE583A5` | 2.5% | 0.63% |
| `ldsfld.o` `0xE56E66` | 2.4% | 0.60% |
| `newobj` `0xE56152` | 1.9% | 0.48% |
| `ret` `0xE591FF` | 1.7% | 0.42% |
| all 22 superinstructions | 3.2% | ~0.8% |

Inside `callvirt`, 1,518 of 3,794 samples sit at `0xE54AEC`, the instruction after the receiver's vtable load, and 449 at `0xE54AFD`, after the cache compare. So the cost is a cache miss on the receiver object, not the lookup [inferred from PC placement]; the miss path `0xE51FC0` is 0.51% self, mostly from `0xE59FD0`, not `callvirt` (docs/29 §5). Inclusive shares of helpers (first 12 TS3W frames, 74,363 samples with a TS3W frame): native IC call `0xE52630` 8.1%, EA native bodies `0xE525C0` 4.9%, static-field helper `0xD89CD0` 1.8%, yield frame save `0xE53620` 1.4%, `0xD8A8E0` 1.5%, IC transition `0xDA5970` 1.2%, transform `0xE643B0` 0.00%.

## 2. GC (Boehm 7.x, EA build)

| Item | Finding | Tag |
|---|---|---|
| Version | Boehm 7.x (7.1 by env-var set and shape), Win32 thread table kept, `LOCK()` compiled out (`GC_allocate_ml` `0x1234320` never entered) | verified table and lock; version inferred (docs/57, docs/120) |
| Allocation entries | `GC_malloc` `0xE4BE30`, `GC_malloc_atomic` `0xE4BDC0`, `GC_malloc_uncollectable` `0xE4BF90`, `GC_malloc_explicitly_typed` `0xE50DE0`, all lock-free fast paths, slow path `GC_generic_malloc` `0xE4BCE0` -> `GC_allocobj` `0xE4A2B0` / `GC_alloc_large` `0xE4BA90` | verified (docs/57 §1) |
| EA fast-path edit | `0xE4C1E0` after each pop: clear mark bit, store `GC_gc_no` at block `+0x18` | verified bytes; purpose inferred |
| `GC_free` | `0xE4BEB0`, used by task teardown and host | verified |
| Mono wrappers | `mono_object_new` `0xEA36F0`, `mono_string_new` `0xEA40B0`, `mono_array_new` `0xEA30F0`, `0xEA3140` (49 callers) | verified (docs/29 §4.1) |
| `MonoObject` header | vtable pointer only, no sync word (boxed value at `+4`) | verified (I-119-10) |
| Roots | explicit `GC_add_roots` table `0x122FB14` (Mono domain, `mono_gc_init`, runtime-method hash), uncollectable blocks, finalizer/link tables, free-list mark bits, collector registers `0xE4BA10`, collector stack via `[0x11949CC]` -> `0xD71820` | verified (docs/57 §4, docs/120 §1.2) |
| Image sections not roots | `mono_gc_base_init` `0xE69570` stores `GC_no_dls [0x11949A8] = 1` unconditionally at `0xE69598`; its only other references are the two reads in `GC_push_roots` and the env setup in `GC_init` (`0xE4E2A8`). So `GC_register_dynamic_libraries` never runs in the game either | **verified (this note, I-130-6)** |
| TLS | not a root | verified (docs/57 §4) |
| Thread table | 256 x `0x14` at `0x1221000`; only `GC_thr_init` registers (the `GC_init` thread = sim thread, live) | verified (docs/29, docs/120 I-120-1) |
| Stop-the-world | `SuspendThread`/`ResumeThread` on registered threads except the caller, under `GC_write_cs` `0x1222580` | verified (docs/120 §2.1) |
| Calls with the world stopped | `GC_add_current_malloc_heap` `0xE4EC40` never runs on NT; heap growth may reach EA tracker lock `0x9336F0` only when `[0x11DC18C] != 0` | verified (docs/120 §2.2.1); tracking mode 0 in play inferred (I-120-4) |
| Incremental | `GetWriteWatch` on `MEM_WRITE_WATCH` sections; no write barriers | verified (docs/57 §6) |
| Collection driver | `GC_try_to_collect` `0xE4A050` from `MonoScriptHost_Simulate` (per-frame step), `GC_gcollect` `0xE4A0B0` from host `0xD702A0`; budget counter `[0x11F2F98]` | verified (docs/57 §7, glue map) |
| Heap source | `GC_win32_get_mem` = EA `0xD70900` (`VirtualAlloc`, `MEM_WRITE_WATCH`) | verified (docs/118 D4) |
| Heap size defaults | 40 MB initial / 8 MB growth patched by ts3native | verified (docs/15) |
| Finalizers | on demand; only `mono_gc_invoke_finalizers` `0xE697F0` on the sim thread; queue `[0x11F303C]` | verified (docs/57 §5) |
| GC handles | table `0x11959E0`, no lock (`handle_section` `0x11F42F0` never entered); `GC_dont_gc` inc/dec only from handle growth | verified (docs/58) |
| Weak links | `0xE4AAC0`/`0xE4ABE0` via `0xE696C0`/`0xE696E0` | verified |
| Typed descriptors | `GC_make_descriptor` `0xE50F90` at vtable creation, unlocked against a collection | verified (docs/56 §4) |
| Abort sink | `0xD707E0` writes to address 0 after formatting | verified bytes; all 30 callers being error paths inferred (I-118-2) |
| Empty lock hooks | 36 calls to `0x5BFB90`, 42 to `0xC0FD60` from Boehm | verified bytes; role inferred (I-118-3) |
| EA "never stop" expand | `GC_collect_or_expand` -> `0xD70800` -> `0xE4A320` | verified (docs/118 D4) |
| How the game roots task states | states are collectable `GC_malloc` blocks; held by host structures | unknown (G-B11, I-119-41) |
| P3 (M5 lock) | 17 detours + `0xE4B3F0` replacement + `0xE4EC40` ret = 19 sites; built, in-game smoke clean | verified (docs/30 §14, PLAN 2026-10-20) |

## 3. Loader, metadata, class init, caches

| Item | Finding | Tag |
|---|---|---|
| Image source | all assemblies from S3SA resources through EA `0xD6FCB0` on an image-cache miss in `mono_image_open_full` `0xE84140` | verified (docs/119 I-119-2) |
| Assembly hooks | stock only, one caller each (`0xE66240`) | verified (I-119-3) |
| `loader_mutex` | `0x11F43A8`, wrappers `0xE85020`/`0xE85030` (65/89 sites), inline in 5 loader.c functions | verified (docs/29 §5.1, docs/58 §2) |
| Class/name/method/array/generic caches | loader lock for lookup and insert; some hit paths still lock (`0xE6FA90`, `0xE85810`, `0xE6E050`, `0xE706A0`, `0xE6DD30`) | verified (docs/58 §1) |
| Class init | `mono_class_init` `0xE6EE20`, fast exit `class+0x14` bit 0 | verified |
| EA interface-offset layout | `0xD790A0` (EASTL hash map, writes `class+0x46/+0x48/+0x4C`); **every call site holds the loader lock**: `0xE6EE20` (`0xE6F443`, `0xE6F537` between lock `0xE6EE57` and unlock `0xE6F555`), `0xE6E050` (`0xE6E266` before unlock `0xE6E26E`), `0xE6A480` (after lock), `0xE6CCD0` (callers `0xE6EBA0`, `0xEABA00`, `0xEABD90` all lock first) | **verified (this note, I-130-5; closes I-118-4)** |
| Vtables | fast path `0xEA2AD0`, slow `0xEA1E30` under domain lock then loader lock | verified (docs/58) |
| Class constructors | `0xEA3370`, fast exit `vtable+0x18` bit 1, `type_initialization_section` `0x11F4574` + per-class lock | verified (docs/58) |
| Interned strings | `ldstr_section` `0x11F45A0`; literals interned at transform | verified (docs/58) |
| Internal-call table | sorted static tables `0x10B4C68`/`0x10B4D28`, `icall_hash` `[0x11F436C]`, loader lock | verified (docs/58) |
| Marshal wrappers | `marshal_mutex` `0x11F43E4` | verified (docs/58) |
| Reflection hash | `[0x11F46F0]`, created after unlock | verified (docs/58) |
| Type-equal / type-object path | `0xEA8A00` -> `0xEBBDE0` -> `0xEA8720` (S3PP MTEH caches it) | verified chain; `0xEA8A00` = `mono_type_get_object` inferred (I-118-7) |
| `mono_defaults` | `0x1220E40`; accessor order matches 1.2.3 | inferred (I-118-5) |
| `MonoClass` fields used | `+0x14` init bits, `+0x46`/`+0x48`/`+0x4C` interface layout, `+0x94` methods, `+0x98` `byval_arg`, `+0xB8` runtime info, `+0xBC` vtable slots | verified (docs/58, docs/104, I-119-32) |
| `mono_class_get_full` | `0xE6F840` | verified (I-119-31) |
| `mono_class_is_assignable_from` | `0xE6FD00` (calls `mono_class_init` and `Class_GetInterfaceOffset` `0xD70870`; 49% from `isinst` `0xEA3820`) | inferred name (calls verified) |
| Static-field helper | `0xD89CD0` (EA): hash lookup `0xE45F00`, `mono_domain_get`, `mono_class_vtable`, `mono_runtime_class_init`, special statics `0xEBAB30`, on each call | verified calls; per-call cost and cacheability unknown (G-I4) |
| Dormant sections | `0x11F44EC`, `0x1220FE0`, `0x11F42D4`, `0x11F4314`: initialised, never entered | verified; roles unknown (G-B5) |
| Transform at run time | 0 play samples in `0xE643B0`: warm after load | verified (measured, §1.9) |

## 4. Threading primitives

| Item | Finding | Tag |
|---|---|---|
| TLS keys | six: `[0x11F4160]` interp context, `[0x11959DC]` domain, `[0x1195B7C]` `MonoThread` (always NULL), `[0x1220F38]` loader error, `[0x11F43C4]` marshal marker, `[0x11F43E0]` last error | verified (docs/56 §1, docs/120 §3.1) |
| `__declspec(thread)` | `.tls` 8 zero bytes, unused | verified (docs/120) |
| `Monitor` | `Enter`/`Exit` bodies are null checks; `Monitor_exit/pulse/pulse_all` -> `ret`, `test_owner/wait` -> `return 1`, `test_synchronised/try_enter` -> `return 0` | verified (docs/120 §3.3) |
| C# `lock` users | 0 in game scripts; 182 in mscorlib (lazy statics) | verified (docs/120 §3.3.1) |
| `Synchronized` event accessors | 1,174 in game scripts; no exclusion (Monitor no-op) | verified |
| `Interlocked.*` | real (`0xEBA2B0`, `0xEBA1F0`, `0xE66E10`, `0xF4F560`) | verified; 64-bit bodies unknown |
| Managed thread start | `Thread_internal` -> `return 0` | verified |
| `mono_thread_attach` | absent; no EA call into the thread API | verified (docs/30 §12.5, docs/118 D9) |
| Thread-static fields | `0xEBAB30` dereferences the NULL thread object | verified (docs/30 §5) |
| Interruption checkpoint | `0xEBB480` returns on NULL thread | verified |
| `[ScriptMultithreaded]` / who runs the sim | `GC_init` ran on the sim thread; main is not registered | verified live (I-120-1) |
| EA `GeneralAllocator` (eglib `g_malloc` `0xD70A10` -> `0x4E69D0`) | takes `EnterCriticalSection` on the allocator's lock pointer `+0x4E4` when it is non-NULL (`0x4E69D4`-`0x4E6A05`); same in `0x4E5920` (free) and `0x4E6A70` (realloc) | **verified code (this note, I-130-7)**; lock pointer set for `[0x11D4BC8]` inferred |
| P/Invoke last error | TLS `[0x11F43E0]` | inferred (docs/56) |
| Lock order | domain -> loader; `0x11F4130` -> domain; loader -> marshal; cctor section -> per-class; GC (P3) innermost | verified sequences (docs/58 §2) |

## 5. EA modifications vs upstream Mono 1.2.3

D1-D12 are docs/118 §4.3; D13-D20 are added here.

| # | Change | Tag |
|---|---|---|
| D1 | eglib instead of GLib; allocator thunks into EA `GeneralAllocator` | verified |
| D2 | Boehm abort sink `0xD707E0` | verified |
| D3 | Boehm lock hooks folded to empty functions | verified (bytes); role inferred |
| D4 | GC hooks: heap source `0xD70900`, root hook `0xD71820`, never-stop expand, `[0x11EE528]` | verified |
| D5 | interpreter calls into EA: sleep, frame arena, context cells, interface offsets, binder, trampoline memory | verified |
| D6 | `mono_class_init` -> `0xD790A0` (interface-offset layout), inside the loader lock (I-130-5) | verified |
| D7 | image open -> EA `0xD6FCB0` | verified |
| D8 | task states, invoke with state, yield flag, frame lookup by depth `0xE534E0`, bind helper `0xE520E0` | verified |
| D9 | no thread API use; domain and context in TLS | verified |
| D10 | managed references kept in uncollectable cells, no GC handles | verified |
| D11 | store helper `0xE69820` (write-barrier shaped) | inferred (I-118-6) |
| D12 | symbol fix `0xEA1400` / `0xEA1090` | verified |
| D13 | **22 superinstructions** `0x1AB`-`0x1C0`, table `0x108FCD8`, matcher `0xD89930`, peephole `0xE5C660` | **verified (this note)** |
| D14 | **task opcodes** `sim_sleep`/`sim_chkyld`/`sim_chkyld2` `0x1A6`-`0x1A8`, named in the opcode table | verified |
| D15 | **flat frame records** (63 per C activation, finally stack per record) and the frame arena | verified layout; "not upstream" inferred |
| D16 | **`callvirt` inline cache** in data items | verified code; upstream 1.2.3 mint had none [inferred] |
| D17 | **native method bodies** (`RuntimeMethod+0x24..+0x2C`, binder `0xD9A7B0`, 1,085 methods) | verified |
| D18 | `MonoObject` without sync word | verified (I-119-10) |
| D19 | `Monitor` and `Thread_internal` stubbed | verified |
| D20 | filter clauses abort (`g_assert_not_reached`) | verified code; whether upstream mint also lacked them inferred |

## 6. Counts by component

Counted from the Tag columns of §1-§5 (a row with a verified part and an inferred or unknown part counts once, under its weakest tag):

| Component | Rows | Verified | Inferred | Unknown |
|---|---|---|---|---|
| Interpreter (§1.1-§1.8) | 63 | 48 | 7 | 8 |
| GC (§2) | 25 | 19 | 5 | 1 |
| Loader, metadata, class init, caches (§3) | 20 | 15 | 3 | 2 |
| Threading (§4) | 14 | 11 | 2 | 1 |
| EA modifications (§5) | 20 | 15 | 5 | 0 |

Before this note the interpreter rows of §1.2-§1.5 (dispatch, opcode table, superinstructions, frame records, exception search) were unknown or only named in docs/29 §1.2; the rows there without a doc reference rest on this note's reads.

## 7. Gap register

Hours are wall-clock for Claude with agents (CLAUDE.md). A static step is ~20-60 min, an emulator test (docs/63) ~1-2 h, a monohost test (docs/119) ~1-3 h, and a live probe is a build (~30 min) plus one game job (8-15 min). Game jobs are listed separately. While Mono game runs are parked (memory: Mono static only) the live items wait for Rodney's go.

### 7.1 (a) Script stutter: interpreter fast paths

| # | Rank | Unknown | Why it matters | Cheapest closing job | Hours | Game jobs |
|---|---|---|---|---|---|---|
| G-I1 | 1 | Which managed methods and call sites carry the ~43% call/return share (callee histogram, top callers per callee) | picks the targets for getter inlining, new superinstructions or option-b native replacements; today we know the opcode, not the method | live probe: sampler reads `[0x11F4170]` -> record array -> `MonoInvocation+4` -> `RuntimeMethod+8` -> `MonoMethod` per sample (chain verified here); name with `0xE72010` offline | 1-2 h | 1 (BP, 10 min) |
| G-I2 | 2 | Gain of a transform-time inliner for trivial callees (`ldthis+ldfld+ret` getters, constant returns) | call overhead is ~43% of interpreter self (~110 ms/s of ~25% sim-thread share [inferred]); each inlined call skips push, arena and return | monohost test: transform the G-I1 top methods in the host, count inlinable call sites, then an emulated A/B of one method | 3-6 h after G-I1 | 1 A/B night |
| G-I3 | 3 | Which IC is behind the loader-lock callback `[0x11EE6CC]`, and contention vs call rate | ~14 ms/s of `0xE85020`/`0xE85030` time (docs/29 §5.1) | live probe: `[IcLockCheck]` is built (counters v15); one BP job | 0.5 h | 1 |
| G-I4 | 4 | Whether `0xD89CD0` (static-field address, hash lookup + vtable + class-init check per call) can be cached per field | 1.8% inclusive (~18 ms/s [inferred: 1% ~ 10 ms/s]); classes never unload, so the address is stable after class init | static RE of `0xD89CD0`/`0xD89C60` and their callers (which native bodies, key) ~1 h; then an emu test of a cache (docs/63) | 2-3 h | 1 A/B |
| G-I5 | 5 | Receiver-load stall in `callvirt` (`0xE54AEC`, 7.7% of interpreter self): which objects are cold | if a few hot types dominate, prefetching or a managed-side change (cache the field) helps; not fixable in the dispatch | needs G-I1 (call site -> receiver type); then static | 1 h after G-I1 | 0 |
| G-I6 | 6 | Pair frequencies of base opcodes in hot methods (candidates for new superinstructions) | the 22 EA superops take only 3.2%; new ones need new handlers and a jump-table extension (`cmp 0x1C0` at `0xE544DB`) | monohost: dump mint code of the G-I1 methods (dumper `0xE5A7C0` or own walker with the oplen table) and count n-grams weighted by samples | 2-3 h after G-I1 | 0 |
| G-I7 | 7 | MTEH (S3PP) effect on `0xEA8720`/`0xEBBDE0` without the route-worker confound | ~20-30 ms/s if confirmed (docs/29 §5) | live A/B, S3PP ini on/off | 0.3 h | 2 (one load each) |
| G-I8 | 8 | Roles of the second-level jump tables `0xE59F84`, `0xE59FB0` | completes the handler map; low value | static | 0.3 h | 0 |
| G-I9 | 9 | Yield frame save `0xE53620` and resume `0xE53F18`: cell layout and cost per yield | 1.4% inclusive; a cheaper save (reuse cells) is a contained change | static RE ~1 h; monohost test of a task yielding in a loop | 2 h | 0 |
| G-I10 | 10 | Dispatch rewrite (threaded code) gain | dispatch is 6.3% of interpreter self (~1.6% of all samples): ~16 ms/s ceiling [inferred] | not before G-I1/G-I2; emu harness can time a handler loop | 4-8 h | 1 A/B |

### 7.2 (b) Managed code on a second thread (M5/M6)

| # | Rank | Unknown | Why it matters | Cheapest closing job | Hours | Game jobs |
|---|---|---|---|---|---|---|
| G-B1 | 1 | P4 `FrameTls` in game: `TlsAlloc` returned 102/103, outside the 64 inline TEB slots (PLAN 2026-10-20) | without P4 the worker must not interpret in game: blocks Mode R jobs | build: rebuilt blocks read `fs:[0xF94]` (TLS expansion array) + `(idx-64)*4`, or take the two keys in `DllMain` before the game; selftest with forced high indexes | **built 2026-10-20 (`2f4c595`, merged `a92111c`): `FrameTls=1` reserves the pair in `ApplyMonoThread` at DLL load; selftest ok** | 1 smoke left |
| G-B2 | 2 | How often game tasks end with frames on their arena chain (`arenaRelNonEmpty`, I-120-22) | decides whether `ArenaFix` must also ship single-threaded (pool duplicates are latent corruption) | live: counter exists (`ts3native_mtprobe` v2); any BP job with `[MonoThread] GcLock=1` | 0 h build | 1 |
| G-B3 | 3 | F1 (`N2mPrivate=1`, worker-private call records at `0xD8A8E0`) in game | 59 of 78 binder bodies in the closure reach `0xD8A8E0` (docs/122 §12.1) | live Verify job with the worker idle, then Mode 1 | 0 h build | 1-2 |
| G-B4 | 4 | `[ThreadStatic]` fields in allow-listed code (`0xEBAB30` faults on the NULL thread object) | a worker hit is a crash, not an abort | static: scan the call index for `ThreadStaticAttribute` fields reached from the docs/122/126 closures | 0.5 h | 0 |
| G-B5 | 5 | Roles of the dormant sections `0x11F44EC`, `0x1220FE0`, `0x11F42D4`, `0x11F4314` | code that a stock build would guard and this build does not | static: users of the matching 1.2.3 code (by assert strings near the init sites) | 0.5-1 h | 0 |
| G-B6 | 6 | Host code `0xD83E22`-`0xD848D6` that calls the arena functions (no Ghidra function) | a sim-thread arena user the P3 lock must cover; confirm none can run during a worker job | static: define the function, list its callers | 0.5 h | 0 |
| G-B7 | 7 | Lock pointer `+0x4E4` of the Mono `GeneralAllocator` `[0x11D4BC8]` is set | if NULL, eglib `g_malloc` from a worker races the sim thread (transform, hash growth) | static: writer of `+0x4E4` in the allocator constructor; else a live read | 0.5 h | 0 |
| G-B8 | 8 | How the game roots collectable task states (I-119-41) and what EA does after a task ends by exception with `[0x11F4170]` dead (I-119-43) | matters once P4 makes these per thread | static RE of `ScriptHost_RunTask` `0xD7F000` and the task list | 1 h | 0 |
| G-B9 | 9 | Residual indirect allocator path from the route planner and other native workers (docs/29 §4.4) | a foreign allocation corrupts free lists with or without M5 | live: `gcForeignAllocs` design (docs/29 §4.5), slow-path detour | 1 h | 1 |
| G-B10 | 10 | Warm-up completeness for `mscorlib` lazy statics guarded by no-op `lock` | first use on two threads at once races | monohost Verify: run the worker closure cold and count slow-path entries (`0xEA1E30`, `0xEA3370` past the fast exit, `0xE51400`) | 1-2 h | 0 |

Other open items, lower value: transparent-proxy identity of `mono_defaults+0x80` (static, 0.3 h); `ThreadContext+0x14/+0x15` roles (static, 0.3 h); frame record `+0x18`-`+0x24` (static, 0.3 h); `Interlocked` 64-bit bodies (static, 0.2 h); filter clauses in mods (scan mod DLLs for clause kind 1 when a user reports an abort at `interp.c` line `0x1C13`).

## 8. Static closes made for this note

All in docs/51 §175.

1. Opcode table, names, operand lengths and handler addresses: `docs/data/mint-opcodes.csv` (I-130-1).
2. EA superinstructions: table, matcher, peephole pass, sequences (I-130-2).
3. Frame record array, depth limit, `MonoInvocation`, task-state, `ThreadContext` and `RuntimeMethod` offsets; frame -> method chain for a sampler (I-130-3).
4. Exception search: two passes, clause layout, filter clauses abort (I-130-4).
5. `0xD790A0` always inside the loader lock (I-130-5, closes I-118-4).
6. `GC_no_dls` set unconditionally: image sections are not roots in the game either (I-130-6, raises I-119-37 for the game to verified static).
7. EA `GeneralAllocator` locks per call when configured (I-130-7).
8. Opcode-level split of interpreter self time from existing samples (I-130-8, measured, attribution approximate).
9. `callvirt` monomorphic inline cache; its hot spot is the receiver load (I-130-9).

## Reproduce

- PE reader plus capstone 5 (`pip install capstone`), Ghidra bounds from `game-copy/analysis/functions.csv`. Jump table: 449 dwords at `0xE59880`; names: `char*` at `0x11949E0 + 4*op`; superop entry `k`: 72 bytes at `0x108FCD8 + 72*k` (`u32` hash, `u16` count, `u16[count]` opcodes), opcode `0x1AA + k`.
- Sample split: for each `probe-out/profile/*simstack*.jsonl` line, take the first `TS3W.exe` frame among the first 4. If it is in `0xE53EB0`-`0xE59880`, bucket it by the greatest handler start <= PC, with the six shared blocks of §1.9 added as starts. The CSV column `handler_self_samples` is that count for the first opcode of each handler.
- Lock checks: for each caller of `0xD790A0`/`0xE6CCD0`, the order of its calls to `0xE85020`/`0xE85030` and the target.
