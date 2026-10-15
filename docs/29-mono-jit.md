# 29. Mono JIT feasibility and a second managed thread (PLAN lane H, H4)

Static analysis only (Ghidra headless on the `game-copy/ghidra-h1` copy project, string scan of the Steam `TS3W.exe`, decompiled `mscorlib.dll`). No game run. Addresses are for the Steam exe, image base `0x400000`. Tags: [verified] = seen in the binary or decompile, [community-reported], [inferred] = reasoning, not yet confirmed.

Questions: (1) which Mono is embedded, why there is no JIT, and what it would take to speed up script execution (~430 ms/s of sim-thread time: interpreter 28.5% + Mono runtime 14.8%, docs/28 N1+N2 [inferred: sample shares read as ms/s of a busy thread]); (2) can any C# run on a second thread (docs/28 open question 1).

## Summary

- **Mono version:** class libraries are **Mono 1.2.3** (`mscorlib` `Consts.MonoVersion = "1.2.3.0"`, `Environment.mono_corlib_version = 54`, metadata runtime string `v2.0.50727`, i.e. the 2.0 profile) [verified]. The runtime is an EA branch of Mono from the same era: the **old "mint" interpreter** (`..\..\mono\mono\interpreter\interp.c`, `mintops.c`, `transform.c`), `mono\eglib`, `mono\arch\x86\tramp.c`, and Boehm GC with a Boehm 6-style Win32 thread table (§3.1) [verified strings]. Exact upstream tag of the runtime is not printed anywhere [inferred: 1.2.x].
- **JIT verdict: not feasible.** There is no JIT in the exe (no `mini` source paths, no "JIT" string, only `tramp.c` emits x86 code, for native-call trampolines) [verified]. Swapping in a period JIT (option a) breaks on EA's task model (yieldable script tasks keep their interpreter frames in GC-heap memory and resume via `setjmp`, §1.3), on hundreds of host sites that read interpreter internals, and on the GC (§3). Estimated cost: person-months to years; risk: very high. Not recommended.
- **Best option: (b) + (c), incremental.** Native or cheaper-C# replacements for the hottest managed methods through the existing patch host (docs/04 F8), plus caches on the hottest Mono runtime helpers (type checks, IC trampolines, method lookup). Realistic total **~40-120 ms/s** of the ~430 ms/s, in steps of 5-30 ms/s that can each be A/B tested [inferred].
- **Second managed thread: not safe today, but no longer a hard wall.** The GC registers only the thread that initialised it, scans only the collecting thread's own stack, and allocates without a lock; the interpreter keeps the current task in a process global [verified]. The interpreter TLS slot itself is per thread and method compilation is locked [verified]. A native patch (register worker threads, replace the GC's `push_other_roots` hook, lock allocation) could make a worker GC-safe, ~1-2 weeks [inferred]. Shared game state (docs/28 blocker S) remains the larger cost for autonomy offload.

## 1. Embedded Mono and why there is no JIT

### 1.1 Version evidence

| Evidence | Value | Tag |
|---|---|---|
| `mscorlib` `Consts.MonoVersion` / `FxVersion` | `1.2.3.0` / `2.0.0.0` | verified (decompiled `mscorlib/Consts.cs`) |
| `System.Environment.mono_corlib_version` | 54 | verified |
| Metadata version string of `mscorlib`, `System`, `ScriptCore` | `v2.0.50727` | verified (BSJB header) |
| Runtime source paths | `mono\mono\interpreter\{interp,mintops,transform}.c`, `mono\mono\metadata\{appdomain,assembly,boehm-gc,class,gc,icall,loader,marshal,object,reflection,threads,...}.c`, `mono\mono\arch\x86\tramp.c`, `mono\eglib\src\*.c`, `mono\mono\utils\*` | verified (string scan) |
| JIT paths (`mono\mono\mini\*`), "JIT", AOT strings | none | verified (absence) |
| Corlib version check message ("expected interface version") | none: the check is removed or never built | verified (absence) |
| Interpreter flavour | old mint (2004-2008 line, before upstream removed it); not the 2017+ `mono/mini/interp` | verified path; dating community-reported (Mono history) |

### 1.2 Method compile path

- Interpreter main loop `0xE53EB0` (`ves_exec_method_with_context`): one `switch` on a 16-bit mint opcode, ~447 case labels, a single indirect jump per instruction (no threaded dispatch); "Unimplemented opcode" at `0xE59708` [verified].
- Lazy compile ("transform", IL to mint): `0xE643B0`, called from `0xE53EB0` (call opcodes), `0xE52B90` and `0xE52B60` (runtime-invoke entry; `0xE52B60` <- `0xD83680`). It takes the critical section `0x11F4174` around the work [verified]. Code generation proper is `0xE5CA90` (most `transform.c` asserts; MonoPatcher's `GenerateCode`, docs/03), result stored as the method's interpreter info (`MonoMethod+0x14`, docs/04 F8).
- Native calls (ICs, P/Invoke): `0xE51400` (`tramp.c`) builds an x86 trampoline per signature, reached from `0xE643B0` and `0xE53EB0` [verified]. This is the only runtime code generation in the exe [verified: only `tramp.c` and `mintops`/`transform` reference code emission strings].
- Interpreter init `0xE5A680`: `TlsAlloc` into `[0x11F4160]`, registers the interpreter's own ICs (`StackFrame::get_frame_info`, `StackTrace::get_trace`, `Delegate::CreateDelegate_internal`, `mono_thread_interruption_checkpoint`) through `mono_add_internal_call` `0xE82550` [verified].
- EA's interpreter binds call targets when a caller is transformed (docs/04 F8) [verified there]. That is already a call-site cache; plain "inline caches for calls" (docs/23 #15) would gain little on direct calls [inferred].

### 1.3 Why no JIT (and why adding one is so hard)

- Why EA chose it [inferred]: one script runtime for all platforms of the time (Mac PowerPC and Intel builds, where Mono 1.2's JIT support differed), predictable memory, and microthreads. Mint lets script tasks suspend mid-method; a JIT cannot do that without per-task native stacks.
- **Task resume `0xE59FD0`** [verified decompile]: each script task (`pState`, docs/18) owns a `ThreadContext` (`pState[5]`) and, unless flag `+0x14B` is set, its frame and argument storage are allocated with `GC_malloc` `0xE4BE30` instead of on the C stack. The current context is put in TLS slot `[0x11F4160]`, `setjmp` guards the run, and `0xE53EB0` executes. So a yielding task's interpreter state lives in GC-heap memory and survives between ticks. JIT-compiled frames live on the native stack and would need fibers or stack copying per task, and the GC would then have to scan every task stack (it scans one, §3.1).

## 2. Option comparison against ~430 ms/s

| Option | What | Cost | Risk | Gain [inferred] |
|---|---|---|---|---|
| (a) Period Mono with JIT at the embedding boundary | Build Mono 1.2.3 `mini` for Win32 x86, redirect the exe's `mono_*` call sites to it | Very high: Mono is statically linked (no exports, every API call is an internal call site); EA host code reads interpreter structures directly (`ThreadContext` chain, `[0x11F4170]`, `MonoMethod+0x10/+0x14`, `host+0xBC8/+0xBD0`, docs/04 F6a, docs/18); 1,759 ICs use the mint trampoline convention; yieldable tasks need a new microthread model (§1.3); two runtimes cannot share the one Boehm heap, and the exe's GC scans one stack (§3.1); mods that patch interpreter internals (MonoPatcher, our patch host F8) break | Very high: crashes, save compatibility (managed heap layout, `PersistWriter`), mod compatibility | On paper 200-300 ms/s (interpreter self time down 5-10x, runtime helpers partly); in practice unreachable |
| (b) Native or cheaper replacements for hot managed methods | Patch host (F8) swaps a C# method for a faster C# version or a stub that calls a new native IC | Low-medium per method; patches apply at startup only (F8) | Low-medium; per-method A/B (`--ab`) | 5-30 ms/s per method. Pure-compute candidates first: motive math (docs/28 S4, 4.2%), query helpers (S7), comparer/boxing hot spots like the fixed walk-style `Enum.Equals` (F11). Not autonomy `Test()` or interaction bodies (arbitrary script). Total ~20-60 ms/s |
| (c) Interpreter and runtime fast paths | Detours on runtime helpers with caches: type check `0xEA8720` (2.2% self), IC trampoline/transition `0xDA5970`, ntdll lock waits (~1.5%) on single-threaded paths, method/vtable lookups; later, hot opcode handlers | Medium; native, needs per-helper RE | Medium (cache invalidation is simple: classes never unload in this game [inferred]) | Targets N2 (~148 ms/s): ~20-60 ms/s. Dispatch rewrite of `0xE53EB0` (threaded code, superinstructions) is a binary rewrite of a 4,400-line function: high risk, ~10-30 ms/s |
| (d) Own template compiler for hot leaf methods | Compile mint code of non-yielding leaf methods to x86 that keeps locals in the same interpreter frame memory | High (weeks-months) | High | Possibly 2-3x on those methods; only after (b)/(c) show which methods matter |

**Recommendation:** (b) and (c) as small, measurable steps. First step: a native sample split of N2 (which runtime helpers, called from which opcodes or ICs), then a cache on the top one; in parallel, one (b) candidate per lane-G run.

## 3. Can C# run on a second thread?

### 3.1 GC thread support [verified unless tagged]

- The Win32 thread machinery is compiled in. docs/28 (H2) said the exe has none of Boehm's thread strings; that was a case mismatch: `"too many threads"`, `"SuspendThread failed"`, `"ResumeThread failed"`, `"GC_stop_world() called before GC_thr_init()"` and `"Failed to find stack base in GC_new_thread"` are present (`0x108E214`-`0x108E29C`). `"Collecting from unknown thread"` is absent.
- Thread table: 256 entries of 0x14 bytes at `0x1221000` (in-use, thread id, duplicated handle, stack base, suspended), max index `[0x11F4124]`.
- **Only one thread is ever registered.** `GC_new_thread` `0xE51070` (registers the *calling* thread) has a single caller, `GC_thr_init` `0xE513D0`, called only from `GC_init` `0xE4E160` (lazy, from the first allocation or collection). There is no `GC_CreateThread`, no `DllMain` attach path and no `GC_register_my_thread`.
- `GC_stop_world` `0xE511A0` / `GC_start_world` `0xE51290` suspend and resume every registered thread except the caller. With one entry, nothing is suspended unless a non-registered thread collects.
- **Only the collecting thread's stack is scanned.** `GC_push_roots` `0xE4D910` pushes static roots, the current registers (`0xE4BA10`) and then calls the hook `GC_push_other_roots` (`[0x11949CC]` = EA's `0xD71820`). `0xD71820` pushes from its own stack pointer to the end of the `VirtualQuery` region of that page, i.e. the current thread's stack only. No code reads the table's stack bases for pushing (refs to `0x122100C` are only `GC_new_thread`, `GC_stop_world` and `GC_get_next_stack` `0xE51360`, the root-exclusion helper), and the exe does not import `GetThreadContext`.
- **Allocation has no lock.** The `GC_malloc` small-object fast path `0xE4BE30` pops the free list without any lock; the critical section `0x1222580` is taken only by `GC_stop_world`.
- Marking runs only on the collecting thread; no parallel marker (docs/13).

### 3.2 Interpreter and host state

- TLS slot `[0x11F4160]` comes from `TlsAlloc` (`0xE5A680`), so every thread has its own value; a new thread starts with NULL and `0xE59FD0` creates a context. **Not a blocker** [verified].
- Transform (lazy compile) is serialized by critical section `0x11F4174` [verified]. Mono's metadata and loader code takes its own locks (ntdll lock time in docs/28 N2) [inferred: stock Mono 1.2 design].
- **Blocker:** the current interpreter state `[0x11F4170]` is a plain global, saved and restored by `0xE53EB0` on entry and exit and read by `0xE534E0` (frame lookup by depth `+0x140`) [verified]. Two threads in the interpreter overwrite each other's value.
- **Blocker:** the host's running-task slots `host+0xBC8` and `host+0xBD0/+0xBD4` are plain fields of the single `MonoScriptHost` (docs/18; a worker call that zeroed `+0xBD0` crashed) [verified there]. Yields, sleeps and host callbacks assume the sim thread.

### 3.3 Verdict

**No C# may run off the sim thread today** [verified, four independent reasons]: a worker is not suspended during collections, its stack and registers are never scanned (objects only it references can be freed), a collection it triggers scans only its own stack and misses the sim thread's, and its allocations race the sim thread on unlocked free lists. Even without GC, `[0x11F4170]` and `host+0xBD0` would be corrupted.

What a fix would take [inferred, design only]:
1. Call `GC_new_thread` `0xE51070` on each worker at start, so `GC_stop_world` suspends it (the machinery exists).
2. Replace the pointer at `[0x11949CC]` with a function that pushes the current stack (as `0xD71820` does) plus, for every other registered and suspended thread, its registers and stack from `GetThreadContext` (resolved with `GetProcAddress`) up to the table's stack base. This is what stock Boehm `GC_push_all_stacks` does.
3. Put a lock around the allocation entry points (`GC_malloc` family, Mono object allocation), or keep worker code allocation-free. Uncontended lock cost on the sim thread is small but must be measured.
4. Give the interpreter's `[0x11F4170]` a per-thread value (patch its few readers and writers to a TLS slot), and keep workers away from yields, sleeps and host callbacks.
5. Then the docs/28 S/E blockers: autonomy reads live world state that other tasks mutate (needs a snapshot). Cost estimate for steps 1-4: ~1-2 weeks plus a stress test; the snapshot work for autonomy is larger.

Test plan, when this is picked up: a dummy worker that allocates and drops managed objects in a loop while the sim thread runs and collects (probe-safety rule), first with steps 1-3, watching for heap corruption.

## Open points

- Which runtime helpers make up N2's 14.8% (native callers split), to rank option (c).
- Which thread calls `GC_init` first (main or sim thread) [not checked]; it does not change the verdict.
- Whether any EA code allocates from other threads today (resource or audio threads calling `GC_malloc`) [not checked]; with the unlocked fast path that would be a latent bug.
