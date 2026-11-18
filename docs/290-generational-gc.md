# 290. Generational GC for the embedded Boehm collector (2026-11-18)

P0a of the generational GC work: what the collector in Steam TS3W.exe 1.67 does today, what a collection costs, which
type and root information exists, and which parts of docs/542 L3 ("precise / generational / moving: not feasible")
hold. Static RE only (Capstone disassembly of `game-copy/Bin/TS3W.exe`); no game run, no code change. Ledger §520.

Tags: [verified] = read in the disassembly or image bytes; [inferred] = reasoning, ledger entry; [measured] = from a
named run; [doc] = established in an earlier doc. EA 1.69 not checked.

## 0. Short answer

| Question | Answer |
|---|---|
| Does EA's build run partial (generational) collections? | **No.** Every cycle is a full one: `GC_clear_marks 0xE4C270` has one caller, `0xE49FDF` in `GC_try_to_collect_inner 0xE49FB0`, and it runs unconditionally at every cycle start. `GC_maybe_gc` (the only place Boehm 6.6 chooses partial vs full) is not in the binary; `GC_full_freq` and the partial counter went with it [verified, §1.2]. |
| What are the dirty bits used for then? | Only to make the incremental full mark correct: each stop-the-world finish attempt re-reads GetWriteWatch and rescans marked objects on dirty pages [verified, §1.3]. |
| Is the partial-collection machinery still compiled in? | **Yes.** Mark state 1 (push marked objects on dirty pages, then roots with `all = 0`) is intact and runs today on every finish attempt: `GC_push_next_marked_dirty 0xE4D120`, `GC_page_was_dirty 0xE4F170`, `GC_push_conditional 0xE4CC00` [verified, §1.3]. |
| Does a generational collector need a software write barrier, precise scanning or moving? | No. Boehm's own design (sticky mark bits: marked = old, unmarked = allocated since the last collection) needs none of them. The page-level barrier already exists and sees every writer (mint, JIT code, EA native code, workers) [verified mechanism; completeness inferred, I-520-3]. |
| What blocks it? | Nothing structural. The work: skip three calls at cycle start for a minor cycle, a full/minor policy, and a check of EA's edits (free bits, block stamp) under sticky marks (§5). The gain depends on one unmeasured number: dirty pages per cycle (§2.3). |
| docs/542 L3 | "Generational: not feasible" is **wrong**. "Moving" stays blocked in practice. "Precise" is partly there and not needed (§4). |

## 1. Current state [verified unless tagged]

### 1.1 Names and globals

| Item | Address | Notes |
|---|---|---|
| `GC_enable_incremental` | `0xE4E450` | called by the host at `0xD7E602`; sets `GC_dirty_maintained` through `0xE4EFA0`, runs a full collection if anything was allocated, reads the dirty bits once, then sets `GC_incremental` |
| `GC_incremental` | `[0x11F2F9C]` | 0 in the image, 1 after `0xE4E4B0` |
| `GC_dirty_maintained` | `[0x11F40F0]` | readers: `GC_initiate_gc 0xE4C2A3`, `GC_push_conditional 0xE4CC07`, `GC_push_next_marked_dirty 0xE4D120` |
| `GC_dont_gc` | `[0x11F30A8]` | |
| `GC_gc_no` | `[0x11F2F90]` | +1 when a mark completes (`0xE49EE5`, `0xE4A01B`) |
| mark state | `[0x11F3078]` | 0 none, 1 push rescuers, 2 push uncollectable, 3 roots pushed, 4 / 5 invalid (docs/287 §3) |
| `GC_objects_are_marked` | `[0x11F3080]` | cleared by `GC_clear_marks` |
| `GC_is_full_gc` | `[0x11F2FB8]` | set to 1 at every cycle start (`0xE49FEF`); cleared in `GC_finish_collection` |
| `GC_need_full_gc` | `[0x11F2FA4]` | written in `GC_finish_collection` (`0xE49A86`, `0xE49AB3`); **no reader** (two references in the image) |
| `GC_used_heap_size_after_full` | `[0x11F2FAC]` | |
| `GC_n_attempts` | `[0x11F2FB4]` | aborted finish attempts of the running cycle |
| step count, attempt cap | `[0x119481C]` = 25, `[0x1194820]` = 40 | variables in EA's build; one reader each besides the cap's three |
| `GC_time_limit` | `[0x1194814]` = 5 | two references: `GC_init` and `min_words_allocd 0xE498B0` (compare with 999999). It times nothing (§2.2) |
| EA budget level | `[0x11F2F98]`, range `[0x11947EC]` = -20 .. `[0x11947E8]` = 20 | raised / lowered in `0xE49DA0` by how many attempts a cycle needed; read by the host at `0xD819B0` |
| `GC_grungy_pages` | `0x1227714`, 0x2000 bytes | 65,536 page bits, index = (address >> 12) & 0xFFFF: one bit per page up to 256 MB, pages 256 MB apart share a bit |
| `GC_written_pages` | `0x122B714` | or-ed from the grungy bits after each read (`0xE4F124`) |
| heap sections | `0x122D714` (start, bytes), count `[0x11F2FC0]` | |

### 1.2 Full versus partial

- Cycle start is only `GC_try_to_collect_inner 0xE49FB0`. After the running collection is finished (`0xE49F10`), it
  always calls: `GC_promote_black_lists 0xE4A7C0` (`0xE49FD5`), `GC_invalidate_mark_state 0xE4C370` (`0xE49FDA`),
  `GC_clear_marks 0xE4C270` (`0xE49FDF`), sets `GC_is_full_gc`, then `GC_stopped_mark 0xE49980` (`0xE49FF9`).
- `GC_clear_marks` walks every block with `0xE4C0F0`: stamp the block (`+0x18 = GC_gc_no`) and zero its 0x80 bytes of
  mark bits, except for uncollectable kinds, which keep their marks. Then mark state 5, `GC_objects_are_marked` 0.
- So no mark bit of a collectable object survives a cycle start: **not generational**.
- `GC_collect_a_little_inner 0xE49DA0` has one caller (`0xE49F49`). Its "no collection in progress" branch is an abort
  message, not `GC_maybe_gc`. `GC_should_collect 0xE49950` has two callers (`0xE493B7` block allocation,
  `0xE4A16D` `GC_collect_or_expand`); neither chooses a collection type.
- No `GC_full_freq` or partial counter: the only code that used them is gone, and `GC_need_full_gc` has no reader.
- Who starts cycles: EA's per-tick call (`0xD819AA`, docs/281), which starts the next cycle as soon as the last one
  is swept; `GC_collect_or_expand 0xE4A120` in incremental mode calls the host thunk `0xD70800` -> `0xE4A320` (start
  if none runs, then finish without a stop function); `GC_gcollect`.

### 1.3 What one cycle does with the dirty bits

1. Start: clear all marks, state 5. `GC_stopped_mark`: stop the world (`0xE511A0`), `GC_initiate_gc 0xE4C2A0` reads the
   dirty bits (`GC_gww_read_dirty 0xE4EFB0`), then `GC_mark_some` until done or until EA's stop function
   (`0xD717B0`) reports the budget spent. With state 5 and no marked objects the mark goes to state 2 (push
   uncollectable objects) and then pushes the roots with `all = 1`.
2. Budget spent: the world restarts with the mark state kept. Later ticks run `GC_collect_a_little_inner`: 25
   `GC_mark_some` steps between stop-function polls, with the world running.
3. Mark stack empty: `GC_stopped_mark` again. The mark state is 0 now, so `GC_initiate_gc` reads the dirty bits and
   selects **state 1**: `GC_push_next_marked_dirty 0xE4D120` pushes every marked object in blocks with a dirty page
   (test `0xE4F170`: no header = dirty, else the grungy bit), then `GC_push_roots 0xE4D910` with `all = 0`
   (`GC_push_conditional 0xE4CC00`: static roots page by page through the same test; non-heap pages always count as
   dirty). If the stop function fires, the attempt is aborted and counted; after more than 40 attempts the finish runs
   with `GC_never_stop_func 0x5BFB90`.
4. `GC_finish_collection 0xE49A50`: finalization, sweep start; the abortable sweep `0xE50380` follows.

Step 3 is exactly what a Boehm partial collection does at its start. The only difference between today's finish
attempt and a minor collection is that today the marks were cleared a few ticks earlier.

### 1.4 `GC_gww_read_dirty 0xE4EFB0`

- Zeroes the grungy bitmap, then for each heap section calls GetWriteWatch (import slot `0xF952D8`) with the reset
  flag and a 1,024-entry address buffer (`0x11F30E0`), repeating while the buffer comes back full. Each returned page
  sets one bit. On failure it warns (five times at most) and marks the whole section dirty.
- Sections come from `GC_win32_get_mem` (host `0xD70900`) with `MEM_WRITE_WATCH` (docs/57 §6).
- One call per `GC_initiate_gc`, so per `GC_stopped_mark`: 1 at cycle start plus 1 per finish attempt (up to 41).
- It runs after the world stop and before the first stop-function poll, so EA's budget cannot interrupt it.

### 1.5 EA edits that matter for sticky marks

| Edit | Where | Effect |
|---|---|---|
| free bits, block header `+0x9C` | set by `GC_free 0xE4BF52` and by the sweep when it builds free lists (`0xE4F440`, `0xE4F947`); cleared per allocation by `0xE4C1E0` (docs/67 §22.6) | "this slot is on a free list" |
| sweep drops marks of free slots | `0xE500D6`-`0xE500E6`: mark word &= ~free word, for each block the sweep visits | an explicitly freed object loses its mark at the next sweep, so its slot is "young" again when reused |
| block stamp `+0x18` | written by allocation (`0xE4C1E0`), new blocks, `GC_clear_marks` (`0xE4C11A`); the sweep skips a block whose stamp equals `GC_gc_no` (`0xE500B6`) | blocks allocated into after the mark ended are not swept in that cycle |
| `GC_free` does not touch the mark bit | `0xE4BEB0` | correction of docs/57 §1 (it sets the free bit; docs/287 §3 already corrected `0xE4C1E0`) |

Writers of mark words in the Boehm range `0xE48E80`-`0xE51E80` [verified scan for stores to header `+0x1C`]: the 8
mark sites and `0xE4CE44` (docs/287, I-516-10), the clear in `0xE4C0F0`, the sweep's free-bit mask `0xE500DA`, and
`GC_set_mark_bit` / `GC_clear_mark_bit` helpers. Nothing else clears marks per cycle [inferred from this scan, I-520-1].

## 2. Cost model

### 2.1 Where the time goes today

- Call-site map of the GC step: docs/287 §1. Per-tick GC on BP: about 120 ms/s, one cycle per ~8.4 s, ~1.0 s of GC
  per cycle, live 90-100 MB in a 356 MB heap [measured, docs/281 §3].
- Sub-timer smoke of 2026-11-18 (`gc-subtimers-measure-1118`, BP): mark + stop-the-world finish = 83% of `gcgMs`
  [measured, reported by the orchestrator; the result table in docs/287 §2.4 is not filled yet].
- So the cost is the full mark of the live heap, every cycle, plus up to 41 dirty-page rescans and root pushes.

### 2.2 The time limit

- `GC_time_limit` (5) is not a pause limit in this build: its only use is doubling the divisor in `min_words_allocd`.
  `GC_timeout_stop_func` is not used; the limit is EA's stop function `0xD717B0`: elapsed µs since `[0x11EE524]`
  against `[0x11922A4]`, gated by `[0x11EE528]`.
- Not covered by the budget: `GC_gww_read_dirty`, `GC_clear_marks`, the world stop, `GC_finish_collection`.

### 2.3 Dirty-page rescans

- Per finish attempt: one GetWriteWatch pass over all sections (about 100,000 pages for 400 MB, at least one call per
  1,024 dirty pages), a walk over every block header (state 1 visits all blocks and tests their pages), a rescan of
  every marked object in a dirty block, and all roots.
- Granularity is the block, not the object: for a small-object block one dirty page rescans all marked objects of
  that 4 KB block; for a large object any dirty page rescans the whole object.
- **Not measured: dirty pages per read.** This number decides the gain of a minor collection. Allocation itself
  dirties pages (free-list links, object init), and new objects go into free slots between old ones (112 MB of
  unmarked slots beside live ones, docs/542 §7.2), so the dirty share may be large [inferred, I-520-2]. Counter to
  add first: bits set in `0x1227714` after each `0xE4EFB0`, and marked objects pushed by `0xE4D120`.

### 2.4 What a minor cycle would cost

Mark work = marked objects in dirty blocks + roots + objects allocated since the last cycle that are reachable.
Unchanged: the sweep (walks every block), finalization, GetWriteWatch. Old garbage is not freed until the next full
cycle, so the heap grows between full cycles; the policy (§5.3) bounds that.

## 3. Type information and roots

### 3.1 Object layout known to the collector [doc: docs/542 §2.2, docs/57 §1; addresses verified there]

| Kind | Entry | Who | Scan |
|---|---|---|---|
| 0 pointer-free | `GC_malloc_atomic 0xE4BDC0` | Mono object.c only: strings, primitive arrays, classes without reference fields (`0xEA14B0`, `0xEA1510`, `0xEA2770`, `0xEA2E70`, `0xEA3EB3`) | never scanned |
| typed | `GC_malloc_explicitly_typed 0xE50DE0`, descriptor in the object's last word | Mono objects whose class has a bitmap descriptor (`0xEA1490`, `0xEA2690`, `0xEA2770`, `0xEA2E70`, `0xEA1CB0`), EA arena chunks (`0xD71900`, `0xD718A0`), `0xE697D0` | only the bitmap's words; each word still passes the conservative "is this an object start" test |
| 1 normal | `GC_malloc 0xE4BE30` | 40 sites: reference arrays and objects without a descriptor, reflection objects, mono-ehash, mint task state, EA glue | every word |
| 2 uncollectable | `GC_malloc_uncollectable 0xE4BF90` | EA host only, 9 sites | every word; always marked |

- Which classes get a bitmap (size limit of the descriptor, arrays of references) follows Mono 1.2.3's
  `mono_class_compute_gc_descriptor` [community-reported: source; not re-read in the binary, I-520-5].
- Six mark procs, table `0x12225E8` (docs/287 §3); EA's `0xE69520` scans arena chunks up to the frame top.
- So the heap is partly precise in layout and conservative in pointer identity. That is enough for a non-moving
  generational collector (it never needs to know that a word is a pointer for certain). It is not enough to move
  objects (§4).

### 3.2 Roots [doc: docs/57 §4, docs/130; order verified in `GC_push_roots 0xE4D910`]

| Root | Size | Conservative? | In a minor cycle (`all = 0`) |
|---|---|---|---|
| static root ranges `0x122FB14` (12-byte entries, count `[0x11F3084]`; callers of `GC_add_roots 0xE4D9F0`: `0xE53070`, `0xE75BF0`, `0xE78DA0`) | Mono static-field blocks and runtime tables; total bytes not measured | every word | pushed in full: the pages are outside the heap, so the dirty test says dirty |
| free-list heads of each kind | small | - | as today |
| finalizer and disappearing-link tables `0xE4A9A0` | per registered object | exact | as today |
| collector's registers and its own stack (`0xE4BA10`; EA `GC_push_other_roots` `[0x11949CC]` -> `0xD71820`) | sim-thread stack depth | every word | as today |
| uncollectable objects (state 2 in a full cycle) | EA cells: task container, arena list nodes, 0x28 / 0x2C-byte cells | every word | only those in dirty blocks (they stay marked, so state 1 covers them) |
| mint frames and eval stacks | 2 KB typed chunks **inside the GC heap**, reached from task state | conservative up to the frame top | no root entry of their own: an old (marked) chunk that was written is in a dirty block and is rescanned; a new chunk is reached from its task state |
| not roots | image `.data`, TLS, other threads' stacks (docs/542 §3) | | |

## 4. docs/542 L3, claim by claim

| Claim in docs/542 | Verdict | Evidence |
|---|---|---|
| "mint keeps raw object pointers in frames and arena chunks, scanned conservatively" | true; blocks **moving** and full precision only | §3.2. A non-moving collector scans them as today |
| "EA keeps managed refs in uncollectable cells and on the stack, never in handles" | true; blocks **moving** only | cells stay marked and are rescanned when dirty (§1.3 state 1) |
| "no write barrier anywhere" | **false as a blocker** | the GetWriteWatch page barrier is in the binary, on, and already feeds a marked-and-dirty rescan (§1.3, §1.4). It needs no store instrumentation |
| "precise: not feasible" | partly present, rest needs work, **not needed** | typed and pointer-free kinds carry layout; kind 1 (40 sites) and all roots do not (§3.1) |
| "generational: not feasible" | **wrong** | sticky mark bits + the existing state 1 path; three calls to skip at cycle start (§5.1) |
| "moving: not feasible" | holds in practice | an ambiguous word cannot be updated, so every object reachable from a conservatively scanned place must stay: stacks, mint chunks, uncollectable cells, every kind 1 object (all reference arrays). Mostly-copying with pinning would pin most of the heap until reference arrays and mint frames get exact maps [inferred, I-520-6] |

## 5. How a minor collection fits (input for the design, P1)

### 5.1 The collector side

- Minor cycle = cycle start without `GC_promote_black_lists` (`0xE49FD5`), `GC_invalidate_mark_state` (`0xE49FDA`)
  and `GC_clear_marks` (`0xE49FDF`). The mark state is 0 there (the previous collection is finished), so
  `GC_initiate_gc` selects state 1 on its own. Everything after that is EA's unchanged code.
- Hook form: retarget the three `E8` call sites to wrappers that return at once when the cycle is minor. `0xE49FDF`
  is already retargeted by `[GC] SubTimers` (docs/287 §1): read the current target at install and chain to it.
- A mark-stack overflow in a minor cycle sets state 5 with marked objects present, and EA's code then rescans every
  marked object (`GC_push_next_marked`): correct, costs one full mark.
- `GC_is_full_gc` stays 1 at `0xE49FEF`; it only drives EA's attempt counter and heap-size bookkeeping.

### 5.2 Remembered set: who consumes what

| Source | Consumer | Complete? |
|---|---|---|
| GetWriteWatch pages (today) | `GC_page_was_dirty 0xE4F170` in state 1 | every user-mode write by any thread to a heap section; no store census needed [inferred, I-520-3] |
| software barrier (`[AutShadow] Satb`, docs/206; JIT stores, docs/507) | could replace the answer of `0xE4F170` (three references: `0xE4CC4E`, `0xE4D175`, `0xE4D1B7`) with a finer card or object set | only if every store path is covered (P0b census; EA native stores are the gap, docs/542 §4). Until then it can only be checked against the page bits, never replace them |

Minor root set: §3.2, last column. No new root code is needed.

### 5.3 Policy

Boehm's own rule: full when `GC_need_full_gc` (still computed at `0xE49A91`-`0xE49AB1`: heap in use grew by more
than the allocation threshold since the last full cycle) or after N minor cycles. Forced collections (`0xE4A320`,
`GC_gcollect`, heap exhaustion) stay full.

### 5.4 Allocation touch points and Apex

The design touches no allocation path: `GC_malloc*`, `GC_free`, free lists, `GC_allocobj`, heap sections and
`GC_win32_get_mem` stay as they are. Touched: three call sites in `0xE49FB0`, optionally the dirty test `0xE4F170`.

- Apex (standalone) ships no GC patch; its only GC hook is the Frame Profiler entry detour on `0xE4A050`
  (developer mode) [doc: docs/187 row 16; Apex engine notes on the Mono GC, local copy]. S3SS: `0xD819AA`
  (Chunky), `0xE511F5` (stop-world), finalizer throttle (docs/68). None is at our sites.
- To check while building: Apex's VirtualAlloc layer must leave `MEM_WRITE_WATCH` on GC sections (a section without
  it makes GetWriteWatch fail, and EA's fallback marks the section dirty: correct, no gain) [inferred, I-520-4].

### 5.5 Exactness

A minor cycle frees a subset of what a full cycle would free, and nothing reachable. Script-visible differences are
limited to when finalizers and weak references of old dead objects fire (later, at the next full cycle); their timing
is not deterministic today either. The household rule is not touched: no Sim decision reads the collector.
Verify mode (P2): after a minor mark completes, run a full mark into a shadow bitmap and require that no object the
full mark reaches is unmarked.

## 6. Open, verify while building

| # | Question | How |
|---|---|---|
| 1 | dirty pages and rescued objects per read (decides the gain) | counter on `0xE4EFB0` / `0xE4D120`, one 10-min BP job |
| 2 | sweep behaviour under sticky marks with EA's stamp skip and free bits (blocks never swept, objects born old) | read `0xE4FF00`-`0xE50380` fully; toy-heap selftest |
| 3 | finalization (`GC_finalize 0xE4AE60`) with sticky marks: no object finalized while reachable | follows from the mark invariant; cover in verify mode |
| 4 | Apex VirtualAlloc hooks keep `MEM_WRITE_WATCH` | log GetWriteWatch failures (EA already warns) |
| 5 | Mono descriptor rules (which classes are typed) | read `0xEA1490` callers' class setup; only needed for moving |
| 6 | EA 1.69 / retail addresses | `tools/port-run.ts` as for docs/287 |
