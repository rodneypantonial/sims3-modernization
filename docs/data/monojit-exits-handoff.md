# Mono compiler: call exits (A) and value-type opcodes (B), handoff

Branch `feature/monojit-exits` (A1-A3 and B1/B3 merged on master, see "A4 / merged base" below; the older branches
`feature/monojit-exits-vt`, `-a`, `-b1` are history). State 2026-11-08. Host only so far:
nothing in `native/ts3native` changed yet, no version taken in `docs/data/builds.json`, no counters reserved, no queue.
The final write-up goes to docs/537 §20; this file is the working handoff and can be deleted once §20 exists.

Task (from the launching brief): the two biggest open compiler gaps. A: most selected hot-method time is held back
where compiled code exits to the interpreter at `call` / `callvirt`. B: value-type opcodes, so the guarded BCL edges
(Dictionary / List generic paths, docs/537 §15/C1) stop bailing. Host first (corpus, verify, replay, census, bench),
new off-by-default `[MonoJit]` keys, counters via `node tools/registry.ts reserve`, native selftests, then the game
port (pair `monojit1108`, next free version past 0.36.196) and correctness jobs (verify + count on BP/IP/SV, ~15 min
each, not run). Measured statically only (docs/207 census model, `tools/jit-hot.ts`, `tools/jit-bench.ts`).

## Status per part

| Part | Switch (host env / game ini) | State |
|---|---|---|
| A call exits | `MONOHOST_JITCALLEXIT=1` / `[MonoJit] CallExit=1` (game key in pair monojit1108b, A5b) | host code in, corpus green, census gain measured; game port built + selftested, not run in game |
| A1-A3 | branch `feature/monojit-exits-a` (on top of d572517d) | done, host only; see "A1-A3 results" below |
| B vt opcodes | `MONOHOST_JITVTOPS=1` / `[MonoJit] VtOps=1` (game key not added yet) | B1 + B3 host code in (branch `feature/monojit-exits-b1`), corpus + replay green; B2, B4 bench rerun, B5 open |
| A4 (merged base) | branch `feature/monojit-exits` = master + `-a` + `-b1` | corpus, replay, census done; jit-bench timing still open (quiet machine); next B2 on this base |

### A5b CallExit, game port (2026-11-08, branch `feature/monojit-a5b` on `feature/monojit-a5` be05ee50) [built, selftested; not run in game]

- `native/ts3native/monojit.cpp`, behind `[MonoJit] CallExit` (default 0; the OK line ends `VtOps=0|1, CallExit=0|1`; ini key in
  `ts3native.ini`). Ported from the host's d572517d, emitter bytes copied as they are (the game's guard block, `EmitExit` lazy pass
  and exit handling match the host's layout):
  1. lazyOk loop: with CallExit a hot K_EXIT and ret.vt keep the lazy body (the exit goes through JitLazyMat). Game-only difference:
     under `DirectLeaf=1` a call site (0xEA-0xED) still clears lazyOk, so DirectLeaf keeps meaning "leaves only" (the host has no
     DirectLeaf; jit-exits runs DirectLeaf=0, where this is the host's rule). Pure icall sites do not clear lazyOk (native, not a call).
  2. Pure icalls: `kPureGetLength/Lower/Rank`, `JitPureIcallsOk` (install, after the exe gate), `JitPureIcall`, `EmitPureIcall`, at
     call / callvirt sites before inline and lazy calls, in both passes. Not counted in `ts3native_counters` (no layout change);
     `jit: compiled ...` ends `, pure icalls` for a method that has one. A mismatch logs `jit: CallExit: the Array icall bytes differ`.
  3. Boxed vt receiver: `JitGuardSite.cls` (the cache's class word) + `unbox`, set in `JitGuardFill`; the guard skips the vt-bit
     bail when CallExit and op 0xEC, then `add ecx, [site.unbox]`. con.callvirt (0xED) keeps the bail.
  Count-mode parts of the host (lazy exit sites, `jitbail`, `jitmat`) are not ported: the game has no count mode.
- Game disassembly checks (game-copy TS3W.exe, Steam 1.67) [verified]: the three icall bodies byte-equal the host's arrays (56 / 57 /
  13 bytes compared by script); dwords at 0x10B58D4 / D8 / DC = 0xE79FC0 / 0xE7A000 / 0xE79FB0. GetLength / GetLowerBound: dim < 0
  or >= [[[this]]+0x10] raise via 0xE772A0 + 0xEA18F0, bounds [this+4] NULL -> [this+8] / 0, else [bounds + dim*8 (+4)]; GetRank
  = byte [[[this]]+0x10]. callvirt 0xE54AD6-0xE54B41: this = [esi_args-8] into [ebp-0x50], null / null vtable -> 0xE593DF, cache
  [ebp-0x24] class compare with [vtable], then `test byte [class+0x14],8` and `test [target+0x44],0x400` -> [ebp-0x50] = this + 4
  (the eval slot keeps the box; ours changes only ecx = B_THIS).
- Selftest `TestMonoJitCallExit` (`monojit-test.h`, after Capture): pure icalls szarray / rank 2 length and lower bound, GetRank by
  call and callvirt, result slot high dword = the word above the args; dim past rank, -1, null this exit at the call with stack and
  esi unchanged; CallExit=0 leaves it an EA call; a callee with a hot exit gets a lazy body only with CallExit and mats at the exit
  (DirectLeaf caller still gets none); guarded callvirt with a boxed receiver: override (0x400) reads box + 4 (unbox 4), inherited
  method reads the box (unbox 0), null receiver exits at the callvirt with nothing changed, CallExit=0 bails. build.cmd selftest ok;
  `tools/selftest-all.ts` 212 PASS 0 FAIL 5 SKIP (the 5 need game-copy/assemblies, absent in the worktree); `tools/hook-sites.ts
  --check` pass (docs/68 row added for the six read addresses).
- Pair `monojit1108b` in builds.json: asi d7f1e4425ff7 (0.36.201; 0.36.200 = monojit1108), ts3fixes 55828c22b72c (= monojit1108).
- Queue `tools/harness/queues/jit-exits.json`: `bp-jit-exits-ce1`, `ip-jit-exits-ce1` (15 min, VtOps=1 CallExit=1, pair
  monojit1108b, gates as vt1 plus OK line `VtOps=1, CallExit=1`). `--dry-run` parses. Not run.
- Merge state: not merged by this agent; the merge agent takes `feature/monojit-a5b` (tip after this line) into master in a held window.
- Next: run jit-exits (smoke, vt0/vt1, ce1); B2 (host) then its game port.

### A5 + B5 vt ops, game port (2026-11-08, branch `feature/monojit-a5`) [built, selftested; not run in game]

- Merged to master first: `feature/monojit-exits` (ea287ba4) and `docs/houseboat-row-verify` (f181c4b8), both clean, no job running.
- `native/ts3native/monojit.cpp`: `EmitLazyCall` B_LVL push `4 + B_LVL` -> `8 + B_LVL` (game push order checked: B_VT is pushed right
  before B_LVL, as in the host; the depth test `opEsp(0x03, EAX, 4 + B_LVL)` runs before any push and stays 4). Not gated.
- `[MonoJit] VtOps` (default 0): kinds K_STFLDVT..K_STOBJVT before K_FCMP, the five `kJitTmpl` rows, group 1024 in `JitTemplates`, the
  emitter cases copied from the host byte for byte (null / bounds exit first, `e.satb` before heap stores, ldobj / stobj.vt size at compile,
  no layout or not a value type = permanent exit). The OK line ends `VtOps=0|1` (switch read-back). ini key documented in `ts3native.ini`.
- CallExit (A design items 1-3) is NOT ported yet: no `[MonoJit] CallExit` key in the game; pure icalls and boxed-vt guard receivers stay host only.
- Selftest `TestMonoJitVtOps` (`monojit-test.h`): group 1024 outside 1023, each op copy / cursor / esi, null, index 3 and -1, enum and
  no-layout ldobj exits. build.cmd selftest ok; `tools/selftest-all.ts` 217 PASS 0 FAIL 0 SKIP; `tools/hook-sites.ts --check` pass.
- Pair `monojit1108` in builds.json: asi 56edfb9a1b73 (0.36.200; 0.36.199 = tier2rows1108), ts3fixes 55828c22b72c (= castrimdiag1108b).
- Queue `tools/harness/queues/jit-exits.json`: bp-jit-exits-smoke (5 min, VtOps=1, stopQueueOnFail), bp/ip-jit-exits-vt0/vt1 (15 min);
  jit ini as jit-batch.json; gates no crash, 0 `jit verify MISMATCH`, scriptErrorsMax 0, `jit: compiled` + OK line `VtOps=<arm>`, nativeRequire
  as jit-batch. `--dry-run` parses. Not run (Rodney schedules it).
- Next: B2 (other agent, host); game CallExit port after it; run jit-exits.

### A4 / merged base (2026-11-08, branch `feature/monojit-exits`) [measured, host]

- Merge order: `feature/monojit-exits-a` (e7486fcf), then `feature/monojit-exits-b1` (24e2e525). Corpus case order: the
  old 212 generator cases keep their indices, then A1 `EXIT_CASES` (212-219), then B3 `VTOPS_CASES` (220-224); monohost
  reports 246 cases (233 at d572517d). `jitList()` = ... `KA_LIST`, `VTOPS_LIST`.
- Corpus verify, 246 cases, `MONOHOST_JITINLINE=2 MONOHOST_JITWIDE=1`, each 0 differ 0 unstable:

  | mode | per-call verify ok | MISMATCH |
  |---|---|---|
  | VtOps=1 CallExit=1 lazy on | 42987 | 0 |
  | VtOps=1 CallExit=1 lazy off | 43936 | 0 |
  | VtOps=0 CallExit=1 lazy on | 42987 | 0 |
  | VtOps=1 CallExit=0 lazy on | 43243 | 0 |

- Replay `probe-out/jit-replay-all.txt --mode verify --lazy`, CallExit=1, INLINE=2, WIDE=1: VtOps=1 and VtOps=0 each 5468
  inputs, 5282 ran, 0 differ, 0 unstable, 186 skipped, 0 faulted, ok 1413749 MISMATCH 0. The first VtOps=0 run stopped at
  input 1703 with "host fault C0000005 while rebuilding" (EIP in monohost.exe +0x25610, the replay's object rebuild, before
  any compiled code ran); the rerun of the same build and flags passed all inputs. A flaky host rebuild, not a compiler
  result [inferred: one fault in 3 full runs, in rebuild code]; look at it if it repeats.
- Census held back (`tools/jit-hot.ts --count`, threshold 1.0 ms/s, same 105.1 ms/s sampled in 32 methods); CSVs from
  `tools/jit-exit-census.ts --census` in `docs/data/results/2026-11-08-jit-exit-census-{d572517d,merged}-ce{0,1}.csv`:

  | group | d572517d CE=0 | d572517d CE=1 | merged CE=0 | merged CE=1 |
  |---|---|---|---|---|
  | callvirt | 28.3 (8) | 22.9 (4) | 15.4 (7) | 10.0 (3) |
  | call | 17.1 (6) | 12.3 (5) | 12.3 (5) | 12.3 (5) |
  | newobj | 7.8 (2) | 9.0 (3) | 7.8 (2) | 9.0 (3) |
  | newarr | - | 4.8 (1) | 4.8 (1) | 4.8 (1) |
  | box / con.boxcallvirt | 2.8 (box) | 2.8 (con.boxcallvirt) | 2.8 (box) | 2.8 (box) |
  | con.callvirt | 2.0 | 2.0 | 2.0 | 2.0 |
  | unbox | 0.5 | 0.5 | 0.5 | 0.5 |
  | **total** | **57.9** (18) | **53.7** (15) | **45.0** (17) | **40.8** (14) |

  Merged = branch `-a` numbers (B1 adds 0.0 ms/s held back, as its own census said). DefaultComparer.Equals (2.8) books
  as `box` on the merged build, as `con.boxcallvirt` at d572517d CE=1.
- jit-bench: `--self-check` OK; timing not run (machine noisy), run `tools/jit-bench.ts --run` on a quiet machine
  (A1 bench cases 29/30 `JitLzAlloc` / `JitLzAllocPlain` and the B1 VtOps 0/1 pair).
- Next: B2 (vt call args / returns in `EmitLazyCall`, lazy ret.vt) on this merged base. A5 game port must also fix the
  identical `4 + B_LVL` push in `native/ts3native/monojit.cpp` (~line 573) to `8 + B_LVL`.

### B1 / B3 (2026-11-08, branch `feature/monojit-exits-b1` from d572517d) [measured, host]

- B1 ops, group 1024, kinds K_STFLDVT..K_STOBJVT before K_FCMP: `stfld.vt` 0x063, `ldelem.any.vt` 0x111, `stelem.any.vt`
  0x112, `ldobj` 0x0FE (value-type classes only), `stobj.vt` 0x100. Handlers re-read [verified, disassembly]: stelem.any.vt
  does check null (0xE5947E) and bounds (unsigned, 0xE5949D); stobj.vt and ldobj call 0xE6F5A0(class, 0), which is
  [class+0x54]-4 once `[class+0x14] & 4` is set, else the layout init 0xE6EE20 runs. Ours: null / bounds exit before any
  change; ldobj / stobj.vt read the size once at compile time and compile as an exit for good if the layout flag is clear or
  the class fails EA's value-type test 0xE52160 (replicated inline: type 0x11 and not enum flag 0x10, or 0x15 with a
  value-type container). EA has no barrier on these stores; ours call `e.satb(0, base, disp, size)` first.
  Not covered: `ldelema` (0x110, 40 sites), `vtldfld.*` (0x4B-0x55, no exits seen in host), ldobj of a non-value type.
- B3: one block before `cases()` in `tools/jit-corpus.ts` (`KB1`, `VTOPS_CASES`, `VTOPS_LIST`), class `JitKB` + structs
  `JitB1` (1 byte), `JitBOdd` (7), `JitBRef` (refs); 5 cases appended last (StFld/null, Elem + bounds/null, Refs ldobj /
  stobj via ref locals / array elements / heap fields / generic ref T of int, string, enum, Gen T[], Coll List / Dictionary).
- Corpus verify (238 cases, `JITLAZY=1 JITINLINE=2 JITWIDE=1 JITCALLEXIT=1`): VtOps=1 0 differ 0 unstable, ok 43156
  MISMATCH 0; VtOps=0 same; VtOps=1 lazy off ok 43794 MISMATCH 0; VtOps=1 CallExit=0 ok 43251 MISMATCH 0.
- Replay `probe-out/jit-replay-all.txt --mode verify --lazy`, CallExit=1: VtOps=1 5468 inputs, 5282 ran, 0 differ, 0 faulted,
  ok 1413749 MISMATCH 0; VtOps=0 identical (List.get_Item / Add, Dictionary.TryGetValue inputs are in it).
- Count run (same flags): exits at the five ops 5593 -> 122 (120 = ldobj of int / string / enum by design, 2 null / bounds);
  non-ret exits 970244 -> 964786. List`1.get_Item 71 -> 2 exits, Enumerator.get_Current 31894 -> 30342, TryGetValue 173 -> 113,
  List`1.Add 844 -> 568. Census held back unchanged: 53.7 ms/s in 15 methods, 0.0 ms/s attributable to any vt op before
  and after (the brief's "ldfld.vt 12.9 ms/s" is GetPrev, held back by callvirt: part A).
- Bench (`jit-bench.ts --run --reps 5 --no-write`): total modelled 19.4 (VtOps=0) vs 18.6 ms/s (VtOps=1), within noise: a
  game job (bp-jit-batch) and the A agent's host runs were on, every "old" ns rose ~20% between the arms. Rerun quiet.

## Measurements so far [measured, host]

Census model: held back = sampled self ms/s of hot methods whose exits per execution exceed 0.1, not counting ret
(`tools/jit-hot.ts`). Runs: `MONOHOST_JIT=on MONOHOST_JITCOUNT=1 MONOHOST_JITLAZY=1 MONOHOST_JITINLINE=2 MONOHOST_JITWIDE=1`.

- Census undercount fixed: before this branch, exits taken inside lazy bodies were not registered as exit sites in
  count mode (EmitExit, lazy pass). Master census: held back 41.7 ms/s. Fair "before" (this build, CallExit=0):
  **57.9 ms/s** (callvirt 28.3 in 8 methods, call 17.1 in 6, newobj 7.8, box 2.8, con.callvirt 2.0, unbox 0.5).
- CallExit=1: **53.7 ms/s** (callvirt 22.9 in 4, call 12.3 in 5, newobj 9.0, newarr 4.8, con.boxcallvirt 2.8,
  con.callvirt 2.0, unbox 0.5). Lazy bodies 707 to 931, guard sites filled 100 to 151, pure icall sites 22,
  boxed value-type guard sites filled 4. Enum.GetHashCode 24685 to 339 exits; get_LotCurrent now compiles;
  Array.Copy exits 2.0 to 1.0 per execution.
- Corpus, verify mode, CallExit=1: lazy on 233 cases 0 differ 0 unstable, per-call verify ok 42585 MISMATCH 0;
  lazy off ok 42783 MISMATCH 0. CallExit=0, same build, lazy on: 233 cases 0 differ, ok 42590 MISMATCH 0.
- Not run yet: replay (`tools/jit-replay.ts --mode verify --lazy` on the merged jit-capture files), `tools/jit-bench.ts`,
  `tools/jit-exit-census.ts` before/after CSVs.

Scratch helpers (git-ignored): `probe-out/jx/run.ts <tag> K=V...` (one monohost run, log to `probe-out/jx/<tag>.log`),
`probe-out/jx/x86d.py <exe> 0xVA count` (capstone disassembly; do not rename to dis.py, it shadows the stdlib).

## A: design (done)

1. Hot exits keep a lazy body. `JitCompiled` lazyOk loop: with CallExit a hot K_EXIT (and a value ret) no longer
   clears lazyOk; the exit writes the frames first (JitLazyMat), as the cold throw exits already did. Gain: callers
   keep calling the callee lazily, the frame is written only on the run that really exits.
2. Pure Array icalls inline (`JitPureIcallsOk`, `JitPureIcall`, `EmitPureIcall`): GetLength 0xE79FC0,
   GetLowerBound 0xE7A000, GetRank 0xE79FB0 [verified bytes, checked at install; icall table 0x10B58D4..DC]. Null this
   and dim >= rank exit to EA (EA raises). Sites: `call`/`callvirt` with iflags 0x1000, not virtual, class System.Array.
3. Boxed value-type receiver through a class-guarded callvirt: EA's callvirt passes box + 4 when the receiver class is
   a value type and the target has 0x400 (0xE54B2C-41 [verified]). `JitGuardSite.unbox` (4 or 0) is set in
   `JitGuardFill`; the site adds it to ecx after the entry check. con.callvirt (0xED) keeps the bail.
4. Count mode: lazy exits are exit sites of their own (EmitExit lazy pass), so the census sees them.

Files: `native/monohost/monohost-jit.cpp` only (globals after `g_jitLazy`; `JitGuardSite`; `JitGuardFill`; EmitExit
lazy pass; block before `EmitFcmp`; `EmitLazyCall`; emitter default branch after the C5 icall block; `JitCompiled`
lazyOk loop; `InstallJit`; `JitCountReport` line `jit callexit: ...`).

## A: findings from the bail census (debug code removed again)

Per-bail counters on lazy call sites (one host count run, CallExit=1):

- Class-guarded callvirt sites: 856270 entries from normal bodies, 171265 from lazy bodies; bails: depth slot 22492,
  no lazy body 431, cache-class mismatch 302. The depth bail is `depth + 1 (+ pending) >= [ebp-0x30]`: no
  MonoInvocation slot at that depth yet. EA fills that slot by alloca on ves_exec's C stack (0xE562E1: [ebp-0x30] =
  depth+1, `mov eax,0x28; call 0xF7E8E6`, [rec] = esp, [eax+0x10] = 0 [verified]). A lazy site cannot do that from
  inside its call block. [inferred] mostly a host artifact (short ves_exec frames per runtime invoke); not checked in game.
- con.callvirt guard sites (0xED): 27633 bails at "no lazy body": the target has none (String.GetHashCode-like
  callees that are not compiled).
- Direct sites: 596856 bails at "no lazy body", almost all `System.ValueType.InternalEquals` (565508, an icall from
  ValueType.Equals), then Array.FastCopy 7383, Array.Copy 5884, Type.internal_from_handle 387.
- Lazy calls 16.1 M; exits that wrote frames 622349 (653069 frames). Dictionary`2.GetPrev keeps 102531 callvirt exits
  per 133925 executions although its guard sites bail only ~23k times: the rest are mats that start in the callee
  (IEquatableOfTEqualityComparer`1.GetHashCode, 48276 ret exits in one instance) and are booked at the caller's call
  site. Next step A2 below.

## A1-A3 results (branch feature/monojit-exits-a) [measured, host]

**A2 cause [verified: count run + code]: the B_LVL push read the wrong word.** In a lazy body's call site the block's level
is pushed as `push [esp + 4 + B_LVL]; inc [esp]`, but B_VT (round 10 C1) is pushed one word earlier, so it read the outer
block's B_CIP (an ip pointer) instead of its B_LVL. Every lazy body at chain level 2 or deeper got a huge level; its own call
sites then failed the depth test (`depth + level + 1 >= [ebp-0x30]`) on every call and wrote frames there. This was
GetPrev's ~102k callvirt exits (all "depth slot" bails at level 2) and nearly all of the old "depth slot 22492". JitLazyMatC
still stopped at the right block (it stops at a level <= 1), so it was a lost-speed bug, not a correctness bug. Fix: `8 + B_LVL`
(`EmitLazyCall`). **The game port has the same line** (`native/ts3native/monojit.cpp` ~573, `4 + B_LVL`): fix it in A5 (or
before, as its own change). It is not gated by CallExit, so it also helps CallExit=0. Chains of level 3+ really run now (corpus
JitKA.Chain5*).

Count-mode census added (kept, count mode only): `jitbail <caller> <word> <op> <lazy|normal> <guard|direct> <reason>=<n>...`
(one counter per bail reason of each lazy call site) and `jitmat <n> <op> <word> <callee>` (lazy-body exits that wrote frames,
by callee and exit position). After the fix the mats left are: ValueType.DefaultEquals 585503 at its `call` to the icall
InternalEquals (no lazy body: an icall that allocates, so no lazy native call; 94% of all mats, but not a sampled hot method),
Array.Copy 25164 (FastCopy icall), Array.Resize 24945 (newarr), IEquatableOfTEqualityComparer`1.GetHashCode/Equals 18007/9403
(con.callvirt to a target with no lazy body). Bails by reason (CallExit=1): no lazy body 766342, depth slot 1560, cache class 449,
boxed vt 16.

**A3 decision: no slot fill; documented.** With B_LVL right, the depth test bails 1560 times in 16.0 M host lazy calls. A
normal-body-only fill (EA's alloca, 0xE562E1-0xE5631F [verified]: d >= [ebp-0x30] -> [rec] = 0, [ebp-0x30] = d + 1; [rec] == 0
-> esp -= 0x28, [rec] = esp, [esp+0x10] = 0; caller depth < 0x3F) was built and measured: depth bails 1559 -> 21, census
unchanged (40.8 both), corpus green, but 5 more instructions on every normal-body site. Dropped; one comment at the depth
test. The remaining bails are fresh ves_exec frames (every runtime invoke) before EA's first call that deep; the same will hold
in game for native-to-managed calls. Not a docs/51 inference: both numbers are measured.

Census, held back (threshold 1.0 ms/s, same sampled ms/s; count runs on this branch):

| build | CallExit=0 | CallExit=1 |
|---|---|---|
| d572517d (handoff) | 57.9 | 53.7 |
| feature/monojit-exits-a | 45.0 | **40.8** (call 12.3 in 5, callvirt 10.0 in 3, newobj 9.0, newarr 4.8, con.boxcallvirt 2.8, con.callvirt 2.0, unbox 0.5) |

GetPrev (12.9 ms/s) is now "compile". Left in callvirt: GameObject.GetComponent 4.5, InteractionObjectPair.Equals 3.7,
ScriptObject.get_ObjectId 1.7 (accessor fixtures; host-only receivers). Lazy calls from lazy bodies 1.02 M -> 1.88 M.

A1 corpus (`tools/jit-corpus.ts`, one block "docs/537 §20 A1" before the accessor table, cases appended last as EXIT_CASES,
list entries KA_LIST): 8 cases, 241 in all: pure icalls (szarray, rank 2/3, non-zero lower bounds, Rank; dim past the rank,
negative dim, null this), boxed struct receivers (override = box + 4, inherited ValueType.GetHashCode = the box, interface
call that mutates the box, polymorphic interface site, runs of one class, null receiver), lazy callee with a newobj exit,
a five-deep lazy chain (exit at level 5), DivideByZeroException at level 5 after a frame write (thrown and caught in the
compiled caller), exception after the mat. JitKA.Pure takes its arrays from the case body: allocating Array.CreateInstance
inside the verified method gave one verify MISMATCH in every mode (fresh-object pairing of the verifier, case hash equal).
Bench case 29/30 `JitLzAlloc 64` / `JitLzAllocPlain 64` (HostTest.LzAlloc: newobj at the first instruction of every call),
added to `CALL_CASES` in `tools/jit-bench.ts`; not timed yet (A4, quiet machine).

Corpus verify on the final build, 241 cases, 0 differ, 0 unstable in each mode: CallExit=1 lazy on ok 42552 MISMATCH 0;
CallExit=1 lazy off ok 42854 MISMATCH 0; CallExit=0 lazy on ok 42637 MISMATCH 0. Still open for A4: replay verify --lazy,
jit-exit-census CSVs, jit-bench (the game ran correctness jobs, bp/ip-jit-batch, while these host runs ran).

## B: design (not started; for a fresh agent)

Group: c2 mask 1024 (`if (g_jitVtOps) c2 |= 1024;`), new kinds inserted **before K_FCMP** (kinds >= K_FARITH must stay
last, group 512). Already compiled in host and game (C1, #220): ldfld.vt, ldarg.vt, ldloc/stloc.vt, starg.vt,
stinarg.vt, dup.vt, vtresult, ldsfld.vt. Note: the "ldfld.vt 12.9 ms/s" in the brief equals GetPrev's sampled ms/s;
in the host census GetPrev's top exit is callvirt (part A), not a vt op.

EA handlers [verified by disassembly]:
- stfld.vt 0xE56C0A: obj = [esi-16], null -> NRE 0xE5947E; dst = obj + word ip[1]; src = [esi-8]; size = DWORD at
  ip+2; memcpy, no barrier in EA (ours: satb on heap stores per the SATB rule); vt cursor -= align8; esi -= 16; ip += 4.
- ldobj 0xE560CD: class = items[ip[1]]; vt test 0xE52160 (type byte +0xA6 == 0x11 and not enum flag 0x10, or
  GENERICINST via container); size 0xE6F5A0 = [class+0x54]-4, needs class flag 4 (else class init runs: exit);
  [esi-8] = cursor; memcpy; cursor += align8; no null check.
- ldelem.any.vt 0xE57382: arr = [esi-16] null -> NRE; idx = [esi-8] unsigned >= [arr+8] -> IOOR 0xE5949D;
  size = DWORD at ip+2; [esi-16] = cursor; cursor += align8; memcpy(cursor, arr + idx*size + 0x10); esi -= 8.
- stelem.any.vt 0xE575CF: arr = [esi-24], idx = [esi-16], src = [esi-8]; cursor -= align8;
  memcpy(arr + idx*size + 0x10, src); esi -= 24; no barrier in EA.
- ret.vt 0xE5923E: memcpy([inv+8] -> data.p, [esi-8], DWORD at ip+1), leftover check against [inv+0x18], frame return
  0xE543C7. Lazy version (EmitLazyRetVt): `lea eax,[ebx+w3E+8]; cmp esi,eax; ja slow`; dst = [[esp+4+B_RSLOT]],
  src = [esi-8], size = DWORD at ip+1, VtCopy; arena pop [chunk] = ebx; ret. Then allow ret.vt in the lazyOk loop.
- newobj of a value type 0xE561F9: [rec+0x20] = vt cursor then the call block 0xE56287; deep, skipped so far.
Helpers to reuse: `VtLoad/VtStore/VtAdd/VtCopy` (memcpy thunk 0xF7E8A6), `e.satb(w, base, disp, bytes)` (clobbers
edx/eax/ecx, keeps the base), exits via `exitRel[]` before any change.

## Remaining work, split

| Piece | What | Touches | Conflicts with |
|---|---|---|---|
| A1 | corpus kernels: pure icalls (szarray, multi-dim with bounds, bad dim, null), boxed-vt receivers through callvirt (override / no override / polymorphic site), callees with hot exits under lazy (newobj in callee, chains, exception after mat); bench case: always-exiting callee | `tools/jit-corpus.ts` (new list after ACCESSOR_CASES in `cases()`, kernel consts, `jitList()` and its self-check string) | B3 (same file: append-only, merge by hand) |
| A2 | why callee lazy bodies mat so often (622k mats): per-method mat counter in count mode, then fix the top cause (e.g. String.GetHashCode / ValueType.InternalEquals as pure or EA calls without mat) | `JitLazyMat`, `JitCountReport`, maybe `EmitLazyCall` direct branch | B2 (EmitLazyCall) |
| A3 | depth-slot bail: decide (document as host artifact with a docs/51 entry, or a normal-body-only slot fill like EA's alloca) | `EmitLazyCall` depth test | B2 |
| A4 | final host gates for A: corpus verify/on, lazy on/off, replay verify --lazy, jit-exit-census before/after CSV, jit-bench | none (runs) | none; done on the merged base except jit-bench timing |
| A5 | game port of A: `[MonoJit] CallExit`, counters reserved, selftests in `monojit-test.h`, build, version + pair, queue `tools/harness/queues/jit-exits.json` | `native/ts3native/monojit.cpp`, `monojit-test.h`, ini reader, `docs/data/builds.json`, docs/registry.md | B5 (same files: do sequentially, A5 first) |
| B1 | vt field / element / object ops: stfld.vt, ldelem.any.vt, stelem.any.vt, ldobj/stobj vt, kinds + table + c2 1024 | enum before K_FCMP, `g_opInfo` table, emitter switch cases in `JitCompiled`, `InstallJit` env line | A only at `InstallJit` (one line each) |
| B2 | vt call args / returns: lazy ret.vt (EmitLazyRetVt), lazyOk ret.vt, call sites with vt args or returns (vt cursor and return slot word in EmitLazyCall) | `EmitLazyRet` (new sibling), lazyOk loop, `EmitLazyCall` commit part | A2, A3 (EmitLazyCall, lazyOk loop) |
| B3 | B corpus kernels (struct fields, struct arrays, generic Dictionary/List with struct keys, ret of structs through lazy chains) | `tools/jit-corpus.ts` | A1 (append-only) |
| B4 | B host gates (as A4) | runs | none |
| B5 | game port of B (`[MonoJit] VtOps`) | as A5 | A5 |
| D | docs: docs/537 §20, PLAN.md line, docs/index.md line, docs/51 entries (reserve via `node tools/registry.ts reserve ledger`) | docs | each part adds its own paragraph |

Parallel without touching the same functions: A1, A4 (after A1), B1, B3, B4 (after B1). A2/A3 and B2 both edit
`EmitLazyCall` and the lazyOk loop: run them one after the other, or B2 waits for A2/A3. A5 and B5 share the game files:
sequential. Builds: no builds or CPU-heavy host benches while a timing job runs (probe-out/queue/job-running against
golive-unseen-gate2*, hitch-foreign, f1-callpath, final-bundle).

## C: remaining call exits plan (2026-11-08, planning only, no compiler code) [measured from existing host logs unless marked]

Sources (no new runs; no monohost run was needed, `probe-out/queue/job-running` names a bp-castrim smoke, not a jit-batch):
`probe-out/jx/m-count-ce1.log` (worktree `monojit-exits`, merged base) and `probe-out/jx/b2b-count-ce1.log` (worktree
`monojit-exits-b2b`, adds `jitnew`), `tools/jit-hot.ts --count`, census CSV `docs/data/results/2026-11-08-jit-exit-census-merged-ce1.csv`,
callee lists from `game-copy/analysis/callgraph/index.json` (callee set per method; the log does not print the callee, and the
bail word does not say which IL site it is, so site-to-callee pairs below are [inferred] from op kind and callee kind).
Bail row format: `jitbail <caller> <mint word> <EA call | EB callvirt | EC class-guarded callvirt | ED con.callvirt | F4 newobj> <lazy|normal> <direct|guard> <reason>=<n>`.
Branches `feature/monojit-exits-b2` / `-b2b` (not on master) hold the B2 measurement ("B2 measured first, not built": vt-arg and
vt-return calls hold back 0.0 ms/s) and the "B2b-measure" jitnew section, plus an uncommitted newobj.vt edit in `EmitLazyCall`
(worktree `monojit-exits-b2b`, `nvt`, 54 lines). This plan assumes that edit is piece C1.

### What the data says

- **Two numbers per row.** "Held back" (census, 40.8 ms/s) is the whole sampled self time of each method that exits. The model's
  "behind the exit" (CSV `est_ms_s_behind`) is what compiling the exit can plausibly save: summed over all non-ret, non-cold rows it
  is **8.6 ms/s** (call 3.3, callvirt 3.2, newobj 0.8, con.boxcallvirt 0.4, box 0.4, ldelema 0.15, newarr 0.12, con.callvirt 0.09,
  unbox 0.06). The honest ceiling for all of C is about 8.6 ms/s, not 40.8 [model, static]. Pieces below quote both.
- **Seven of the eight call methods never ran in the host.** GetComponent, InteractionObjectPair.Equals, GetObject,
  ElapsedTimeInMinutes, get_Parent, get_ObjectId, GetActorsOfType are absent from the log's `jitcalls`; their bail rows come from
  the accessor fixtures (counts 1 to 35) and their ms/s is "static basis" (e.g. "18 of 111 positions"). Only Array.Copy has real traffic
  (54196 calls). So their reasons are shape, not frequency; a game count run (C0) is the only way to get real exits per site.
- **Whole-run bail traffic by reason** (b2b-count-ce1.log, sum of all sites): `no lazy body` over 99% (EA lazy direct 611219, EC normal
  direct 72951, EA normal direct 54800, ED lazy guard 27475); `depth slot` 1437; `cache class` 442; `null this` 1; `boxed vt` 16.
  Biggest single sites: ValueType.DefaultEquals w16 (call to the InternalEquals icall) 585503 + 803; Array.Copy w80 28065 and w44
  25166 + 1347 (FastCopy icall); IEquatableOfTEqualityComparer`1.GetHashCode w4 18007 / Equals w17 9403 (ED guard). The `JitInl` /
  `JitOut` rows (about 24100 each) are corpus fixtures, ignore.

### Per method and site

| Method (held back / model behind, ms/s) | Site (word, op) and exact bail | Callee | What compiling takes | Risk |
|---|---|---|---|---|
| GameObject.GetComponent 4.5 / 0.98 | w7 EA normal direct `depth slot`=1 | `Type.GetTypeFromHandle` (has a lazy body, `jitlazy chain`) | Nothing: A3 decided depth slot is a host artifact (1559 of 15.8 M lazy calls). Recheck in game (C0). | none |
| | w35 EC normal guard `cache class`=2, `no lazy body`=1 [inferred: the virtual callee] | `ObjectComponent.get_BaseType` (virt, one override per component class); also List`1.get_Item / get_Count (cv, have bodies once the List<ObjectComponent> instance runs) | Compile the overrides (trivial `typeof` getters) so each class has a lazy body: list addition only (C2). A site that sees several component classes thrashes EA's one-class cache: second-level guard (C6) only if C0 shows `cache class` above 1% of the site. | low (C2), medium (C6) |
| InteractionObjectPair.Equals 3.7 / 0.35 (+1.06 ret) | w17 EC normal guard `null this`=1 | `get_Target` / `get_InteractionDefinition` (cv), `Object.Equals` (virt) | `null this` is the exact exit (EA throws NRE): a fixture hit, never compile it. The rest is `ret` frame teardown, counted outside held back. Nothing to build. | none |
| Array.Copy 3.1 / 0.14 (run basis, 54196 calls, 1.0 exit per call) | w80 EA normal direct `no lazy body`=28065; w44 EA lazy direct `no lazy body`=25166 (+1347 normal) [two overloads share the name; w80 is the 5-arg Copy calling FastCopy, w44 the same call seen inside a lazy chain or the 3-arg Copy] | `Array.FastCopy` (icall, returns bool) and, for w44, `Array.Copy` (5-arg) | FastCopy is an icall that does not allocate but writes element memory: a pure icall (like GetLength, `JitPureIcall`) only for same-element-type non-reference arrays, with null, bounds and type checks exiting first; reference arrays need `e.satb` per copied range (SATB rule), so they exit. The 5-arg Copy then gets its own lazy body. | medium (barrier, type-compat exactness) |
| GameObject.GetObject 3.0 / 1.06 | w12 EA normal direct `depth slot`=1 | `ObjectGuid.op_Inequality` or `Simulator.GetProxy` | depth slot: no action (as above). | none |
| | w24 EA normal direct `no lazy body`=2 | `Simulator.GetProxy` (engine icall bound through ScriptCore) and `ScriptProxy.get_Target` (ifaceN) | GetProxy is an engine native (allocates / re-enters the engine): the exit stays. Compile `get_Target` only; low value because the exit stays at GetProxy. | low value |
| SimClock.ElapsedTimeInMinutes 2.7 / 0.78 | w3 EA normal direct `no lazy body`=35 | `SimClock.ElapsedTime(float&)` (static, not in the compile list) | Add `ElapsedTime` to the compile list; the x87-exact float templates exist (census "L: x87-exact float (B2)"). List addition plus an accessor corpus case. | low |
| GameObject.get_Parent 2.2 / 1.76 | w1 call, 2 mats in a lazy chain (`jitmat 2 call 1`), no bail row | `ScriptObject.get_ObjectId` (ret.vt, ObjectGuid), `Slots.GetParentId` (engine native, vt return), `GameObject.GetObject` | get_ObjectId into the compile list (C2); GetParentId stays an engine call (exit). The B2 measurement says vt returns are not the blocker (ret.vt mats 501 of 691778). | low |
| ScriptObject.get_ObjectId 1.7 / 1.04 | w16 EC normal guard `no lazy body`=2 | `ScriptObject.get_Proxy` (call), then `ScriptProxy.get_ObjectId` (ifaceN, 4 implementers: ScriptProxy, PrepareTask, StateMachine, AutoSave) | Compile `ScriptProxy.get_ObjectId` and `get_Proxy` (C2). Polymorphic only in theory: in game the receiver is almost always ScriptProxy [inferred]. | low |
| Members.GetActorsOfType 1.3 / 0.26 | w5 EA, w37 EC, w69 EB, all normal direct `no lazy body` (5, 7, 5) | `GetPrunedSimDescriptionList`, `List<SimDescription>` GetEnumerator / get_Current / MoveNext / Add / `.ctor`, `SimDescription.HasSameCASAGSFlags` / `get_CreatedSim` | In the host the `List<SimDescription>` instances never ran, so no lazy body exists: host artifact [inferred]. In game the generic bodies exist. Left over: `GetPrunedSimDescriptionList` (big, not hot) and the ref `List..ctor` newobj (allocation, C4). Nothing separate to build; re-measure after C1 and C0. | none |
| Array.Resize (newarr) 4.8 / 0.12 (+ ret 0.23) | calls at w20 / w51 `depth slot` (1 to 19 per instance); newarr itself exits (`M: allocation helper`, 0.5 exits per call) | `Array.Copy` (5-arg), `Math.Min` | newarr needs the allocator call (C4). The depth slot bails are the A3 artifact. | high (GC) |
| box / con.boxcallvirt 2.8 (DefaultComparer.Equals) / 0.88 | w13 / w25 `box` exits (324 + 798 mats); ED guard w17 `boxed vt`=16 | `box` allocates; `Object.Equals` callee | C4 (allocation), then C5 (ED boxed receiver). | high |
| con.callvirt 2.0 (IEquatableOfTEqualityComparer`1) / 0.09 | ED lazy guard `no lazy body`: GetHashCode w4 18007, Equals w17 9403; EB w6 165, w25 268 | `T.GetHashCode` / `T.Equals` of the closed generic T | T-specific callees without lazy bodies (host instances). C0 names the real key types in game; then list additions (C2). | low |
| newobj 9.0 (Enumerator.get_Current 5.5, List.GetEnumerator 2.3, Slots.GetParentId 1.2) / 0.83 | F4 exits; all three build value types (KeyValuePair, List`1.Enumerator, ObjectGuid) [verified, jitnew] | the struct ctors (must be in the compile list) | C1: `newobj.vt`, the `nvt` path in `EmitLazyCall` ("What a native newobj.vt needs" in the B2b section). | medium (vt cursor, high dword of the record) |
| unbox 0.5 / 0.06 | `Int32.Equals` class check with cache | none | skip (under the 1 ms/s bar) | - |

### Build pieces

| Piece | What | Touches | Sequential / parallel-safe | Model | Est. wall | Gain: held back / model | Risk |
|---|---|---|---|---|---|---|---|
| C0 | Game count run with `CallExit=1 VtOps=1` on BP/IP/SV: real exits per site and callees (the 7 host-silent methods; cache class vs no lazy body in game). Needs the A5 port (`feature/monojit-a5`, ts3native 0.36.200, not on master) with count output; schedule from 18:00 PHT, not during a timing job. | queue json, `tools/jit-hot.ts --count` | parallel-safe (a game job, no edits) | Sonnet | 10 min agent + 3 x 15 min game | decides C2 and C6 scope | low |
| C1 | Finish `newobj.vt`: take the uncommitted `nvt` edit from worktree `monojit-exits-b2b`; corpus cases (KeyValuePair / Enumerator / ObjectGuid ctors, null class, class-init exit); gates (corpus verify, replay, census). | `EmitLazyCall` (nvt branch), `tools/jit-corpus.ts` | sequential: owns `EmitLazyCall`; C5 and C6 wait for it | Opus (cursor, high-dword semantics) | 45-75 min | 9.0 / 0.83 | medium |
| C2 | Compile-list additions only: `SimClock.ElapsedTime`, `ObjectComponent.get_BaseType` overrides, `ScriptObject.get_Proxy`, `ScriptProxy.get_ObjectId`, `get_Target`, the struct ctors C1 needs, T-specific comparer targets C0 names; regenerate `monojit-list.h` with `tools/jit-hot.ts --emit-native`; one accessor corpus case each. | `docs/data/compile-candidates.csv`, `kJitList` in `native/monohost/monohost-jit.cpp`, `tools/jit-corpus.ts` accessors | parallel-safe (no emitter function); append-only merge in jit-corpus.ts with C1 | Sonnet | 30-45 min | GetComponent 4.5, ElapsedTime 2.7, get_Parent 2.2, get_ObjectId 1.7 / about 3.0 | low |
| C3 | Pure icall for `Array.FastCopy` (non-reference same-element arrays; null, bounds, type mismatch exit first; reference arrays exit), then 5-arg Copy gets its own lazy body. | `JitPureIcall` / `EmitPureIcall` (GetLength sibling), corpus `EXIT_CASES` | parallel-safe with C1 (other function); sequential with C4 if C4 reuses `EmitPureIcall` | Opus (barrier and type-compat exactness) | 60-90 min | 3.1 / 0.14 | medium |
| C4 | Allocation helper for `newarr`, `box`, ref-class `newobj`: call EA's allocator from compiled code with frame state flushed, exits before any change. Hard part: GC reentrancy and the SATB / frame-reader rules with a lazy frame pending. | `EmitExit` allocation path, `EmitLazyCall` (shares vt cursor and mat code with C1) | sequential after C1 | Opus | 2-4 h (design first) | newarr 4.8 + box 2.8 / about 0.6 | high |
| C5 | `con.callvirt` / `con.boxcallvirt`: unbox the boxed receiver for `ED` guards (today the `boxed vt` bail stays for ED), after C4 lets `box` compile. | `EmitLazyCall` guard block (the `op == 0xED` lines) | sequential after C1 and C4 | Opus | 45-60 min | 2.0 + 2.8 / 0.5 | medium |
| C6 | Second-level guard for polymorphic `cache class` sites (small per-site class table beside EA's one-class cache). Build only if C0 shows `cache class` above 1% of a hot site; in the host it is 442 bails. | `EmitLazyCall` guard block, `JitGuardFill` | sequential after C1 | Opus | 60-90 min | unknown until C0 (GetComponent w35 is the candidate) | medium |
| C7 | Study `ValueType.DefaultEquals` -> `InternalEquals` (585503 mats, 94% of all mats; Enum.Equals 9.8 ms/s is mostly `ret` frame teardown, not counted as held back): does the icall allocate, can it be a pure icall, or can the call stay in the lazy body without a mat? Measure first, build only if mat cost is real. | read-only; a build touches `JitPureIcall` | parallel-safe (study); a build is sequential with C3 | Sonnet (study), Opus (build) | 20-30 min study | 0 listed ms/s, mat cost unknown | medium |
| C8 | Gates and port: host gates (corpus, replay, census, bench) after each build piece; game port of CallExit / VtOps / newobj.vt in `native/ts3native/monojit.cpp` (the A5 / B5 files), queue `jit-exits`. | runs; `monojit.cpp`, `monojit-test.h`, `docs/data/builds.json` | sequential, last | Sonnet (gates), Opus (port review) | 30 min gates per piece, 1-2 h port | - | medium |

Order: C0 (measurement, in parallel) + C1 + C2 + C3 + C7 study in parallel (C1 owns `EmitLazyCall`, C2 is data, C3 is `EmitPureIcall`);
then C5 / C6 on top of C1 if C0 supports them; C4 last and only if C0 or the census says allocation exits still matter (model ceiling
about 0.6 ms/s). Expected after C1-C3 is about 4 ms/s of the 8.6 model ceiling; C4-C6 add about 1.2 at higher risk. No build or host
bench while a timing job runs; builds wait for the slot after the timing that starts about 18:00 PHT.

### C7 result (study, no new run) [docs only]

**Verdict: do not build.** At most ~0.2 to 1 ms/s [inferred], below the build risk; nothing listed at stake.

- **Who reaches `ValueType.DefaultEquals`** [verified: `monojit-exits-b2b/probe-out/jx/b2b-count-ce1.log`]: one caller, `System.Enum.Equals` (`jitcalls 57` 585491 calls; `jitedge 57 885/887 EA` -> DefaultEquals, 5 calls elsewhere). `DefaultEquals` itself ran 585555 times; its only exit is the `call` to the `InternalEquals` icall (`jitedge 56 866 EA 585503`, `jitmat 585503 call 16`; another 803 from a normal-body copy). So the 585k are one workload: boxed enum compares (`MintBench`: List/Dictionary generics, boxed `Enum.Equals`, docs/139, docs/207 §6 case 6). Host-only traffic; the game count run (C0) has not been done, so game call counts are unknown.
- **Types** [inferred]: the receivers are boxed enums, not user structs. They already have their own `Enum.Equals`, which falls to `ValueType.DefaultEquals` (that is why the frame is the 4-instruction body in docs/207 §5). "Compile a field-wise Equals per struct type" has no target here: the game's hot struct `Equals` calls (`ObjectGuid`, `InteractionObjectPair.Equals`) are other methods and rows. A pure icall for `InternalEquals` (same class, no reference fields -> memcmp, like the `GetLength` pure icalls in `JitPureIcall`) would remove the mat, but it needs the receiver class layout test in compiled code [inferred; Mono 1.2 `InternalEquals` source not read, so "allocates" in the A2 note above is unchecked: it only needs a fields array for reference-field structs].
- **Cost of a mat** [measured, existing]: boxed `Enum.Equals` + `Enum.GetHashCode` is 679.0 ns interpreted vs 691.9 ns compiled (0.98x, 6.0 switches per call; docs/207 case 6), and the compiled lazy body already carries the 585k mats. So the whole mat plus exit is inside a ~0.34 us call and costs the compiled side at most ~2% of it. No isolated ns per mat exists; none was timed.
- **Sampled game weight** [measured, docs/207 rows, docs/537]: `Enum.Equals` is 9.8 ms/s self (docs/207 #2; 1.7 in the docs/537 run), and `DefaultEquals` / `InternalEquals` appear in no sampler table (the sampler has no icall frames; the icall time sits inside the `Enum.Equals` self row) [inferred]. The Enum.Equals row is mostly interpreter dispatch, call and `ret` teardown, which docs/139 §5 (call/return fast path) addresses, not a mat fix.
- **At stake**: even if the mat were free and the compiled side reached the 1.0x to 1.1x of other call-bound methods, that is <= ~1 ms/s on the 9.8 [inferred upper bound]; from the 0.98x measurement, ~0.2 ms/s. The big enum-compare win is already at the source: the walk-style hook (docs/04) replaced the boxed `Enum.Equals` lookups, and typed comparers (docs/74) are the lever for the rest (~1.0% spread over ~10 dictionaries).
- **Proposed piece**: none. Optional only after C0: if the game count run shows `Enum.Equals` with real exits at `DefaultEquals` w16 above ~10 per ms of sample, add a pure-icall kind 4 `InternalEquals` (no-ref same-class memcmp) beside C3; otherwise drop C7. The 94% mat share is a host-bench artifact, not a game finding.
