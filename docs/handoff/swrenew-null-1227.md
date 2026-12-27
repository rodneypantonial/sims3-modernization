# SwRenew null crash (2026-12-27), static triage, no code change

Fault: AV at interpreter dispatch head (EA 1.69 0xE54525, 1.67 0xE544D5), edi = 0 (script ip). Counts as ours.

## Verified
- 2 hits: far-recover-body-1226-ea (0158) and far-recover-recskip-1227-ea (0656), build 0.36.370-rc1219n, same registers
  relative to the context (ebx=ecx=edx=edi=0, esi=eax-0x18), 33-43 s after start, thread = the jit sim thread.
- "receiver 00000000" is only the static method's missing `this`; nothing about the instance, a delegate or a holder.
- Steam 1.67 disassembly of the common push: flag test `[rm+0x44]&0x100` at 0xE56370, transform 0xE643B0 only if clear,
  `mov edi,[eax]` (rm->code) at 0xE563F8, locals memset at 0xE5643C, then jmp to the head. Registers at the fault are the
  state after that memset (eax = its destination, ecx = edx = 0). So SwRenew was entered by EA's push with rm->code == 0.
  Not a MintCall handler (its McPush zeroes locals inline and dispatches from its own head copy).
- Both crash logs end with `jit: ...ShortcutOn matched`, `...SwCurrent matched`, then the fault. No `SwTable matched`.
  A passing run goes on with `SwTable matched`. So the fault is inside MonoJit's JitPreTransform(ShortcutOn), between
  the transform of SwCurrent and that of SwTable. SwTable is SwRenew's first call, so SwRenew never ran an instruction.

## Inferred / open
- Why SwRenew runs inside ShortcutOn's pre-transform: unknown. The chain holds 3 frames (ShortcutOn, SwCurrent,
  SwRenew) in a fresh non-task context under IdExecGuard < SatbRtInvoke (runtime invoke, asi stack +0x8b4fe / +0x78cc).
  Candidate: class init run by a nested transform calls ShortcutOn while SwRenew's RuntimeMethod is half built.
- Why code == 0: flag set before code is written, or transform returned 0 without code (EA's "already transformed" exit
  at 0xE648D5 under critical section 0x11F4174). Not proven.

## Release v0.3.7
MintCall and MonoJit are on. JitPreTransform is MonoJit code, so `[MonoJit] Enabled=0` should avoid the path (inferred,
not tested). No player report checked.

## Next
- No new logging: `[Crash] NullIp` (already in 201c15d56, not in the crashed build) prints rm+0 and rm+0x44 (header words
  0 and 17). Fold it into the running line. It cannot say who called ShortcutOn; if the next hit does not settle that,
  add one line in JitPreTransform (callee name, thread, nesting depth) for Ts3Fixes methods only.
- Fast repro idea (not built): selftest host that runs JitPreTransform on a caller whose callee's transform re-enters the
  caller. The switch-generation loop in docs/1061 does NOT fit this finding: the fault is at the first transform, not at
  a later SwRenew.
- Candidate fix after proof: no nested pre-transform (or skip it for Ts3Fixes methods). Do not null-check SwRenew.
- Later jobs on any build with MonoJit on can hit it (boot only, rare).

## Second pass: the window (1.67 disassembly, capstone)
- [verified] Transform 0xE643B0: class init of the method's class (0xE64454) before the lock; GenerateCode 0xE5CA90 and the
  flag `+0x44 |= 0x100` (0xE64AE3) under CS 0x11F4174. GenerateCode stores rm->code at 0xE63C8A, before the flag.
- [verified] GenerateCode can fail: one setjmp around a class init it runs for `ldsfld; ldfld` (0xE5E3D4..0xE5E3FD), exit
  0xE63BE5 returns the exception and never writes rm->code. The transform does not check it: it sets 0x100 anyway and
  returns the exception (0xE64AF8). So the method stays "transformed" with code 0; the next caller jumps to 0.
- [verified] JitPreTransform (monojit.cpp:1539) discards IlpXform's result, so a listed callee whose generation failed
  there never raised anywhere; its comment assumed EA would transform again.
- Fix: IlpXform (ilpatch.cpp, owner of every transform) clears 0x100 when a transform returned an exception and left code 0,
  and logs `il transform: failed with no code: <method>`. Selftest in ilpatch-test.h. Load-time path only.
- NOT proven as the cause of the two SwRenew hits: SwRenew is in no compile list (never pre-transformed) and its source
  shows no `ldsfld; ldfld` [inferred, IL not dumped]. SwRenew's reason for code 0 is still open. On the next hit, look for the new
  log line above `[Crash] NullIp`.
- Not looked at: the other transform callers (0xE53EB0, 0xE52B60, 0xE52B90); mempool 0xE9A350 bumps without a lock of its
  own, so an overlap with an rm is a second, unchecked candidate [inferred].
- Also: the logs' `matched` lines are printed before the CloudWarm queue check in JitOne, so before the world is up they do not
  show that JitPreTransform ran. The "inside ShortcutOn's pre-transform" inference above is weak [verified in code: JitOne].
- `selftest.exe --ilpatch` passes. Left: the gate's full run; boot-only repro queue (not written). v0.3.7 has MonoJit on and the same ilpatch path.

## Third pass (2026-12-27): class-init lead, detector, wider fix
- Lead [mechanism verified in 1.67, cause of the 2 hits inferred]: SwRenew inlines Instantiator.TuningSet (`ldsfld; ret`,
  0xE5E0F4-0xE5E189), so generating it runs Instantiator's cctor (0xE5E3FD); a throw leaves SwRenew marked with code 0.
- Fix now: IlpRun handles code 0 (and no +0x24 native body) after any transform result. Success with no code is unmarked and
  transformed once more. Logs `il transform: no code (failed|returned success|second try)` with exception type, message and
  inner chain. No managed stack in native; the cctor body is now in a try that logs `e.ToString()` into AppliedLog.
- Open: a thread that reads flag 0x100 at 0xE56370 after EA set it and before we clear it still jumps to 0.
- Telling the cases apart on a hit (ring lines `mono null ip: ev`, filter SwRenew): `e` then `U` = transform threw; `t`
  code 00000000 then `U` = success without code (0xE63BE5); `e` on one tid and `t` code 00000000 on another = lock waiter
  (0xE648D5); `t` with nonzero code, 0 at the crash = record overwritten. `P`/`Q`/`D` show pre-transform / CloudWarm; a
  `T` with no `P` = lazy call. The `no code` line survives even if the ring has moved on.
- Checked: `selftest.exe --nullip` and `--ilpatch` pass, build-fixes.ts compiles. The whole native selftest stopped at
  `rwait-test.h:109 k.rwTimeouts > 0` (not touched here, timing; not rechecked alone). No selftest-all, gate or game run.

### Not built: deterministic repro
Test build of ts3fixes only (`#if`): throw once in Instantiator's cctor at a point reached by the class init that SwRenew's
generation starts, outside the new try. First prove from the managed call order that SwRenew's transform is what starts that
init (Apply -> ShortcutOn would make it a recursion, not a first init). Arms: old native (crash), new native (no crash,
`no code (failed)` line). One boot each. Note a throw at the cctor's end may not reproduce if Instantiator is initialized earlier.

### Not built: boot queue
Rate: 2 hits in 564 launches on asi rc1219d since 12-18 (0.35 %): 843 boots for 95 %. Same repro `far-claims-tied-sv`
(both hits): 2 of 26: 38 boots, about 2 h at ~3 min a boot [estimate]; small sample and mixed packages, weak. Template: job
frb-claims-tied-recskip in far-recover-recskip-1227-ea.json (new game, -disablestoryprogression, fixes package
far-recover-body-1226-ea169); quit after the world is up. logRequire `mono null ip: ring on` (else HOLLOW), logForbid
`mono null ip: eip` and `il transform: no code`. Window-widening arm: `[Crash] NullIpDelayMs=5` (logs `DELAY MODE`).
Smoke of 2 boots first. Needs: asi build from this branch, pins, builds.json row, gate papers.

## Fourth pass (2026-12-27): cause found, fixed in 71dc330e9
- Cause (other agent's notes, key points checked in code): both hits ran asi rc1219b (no viewer code 40) with a newer
  fixes package. `NativeGateOff` added to `AppliedLog()` before `Apply` had made the list: NRE in the Instantiator
  constructor, `Apply` never ran, the agent's later reflected `ShortcutOn` got `SwRenew` without code. A package/asi
  mismatch, not timing. [verified: Fixes.cs:61-62, :799, NativeGate.cs; inferred: the reflected call as the trigger]
- Step 1 of the old lead is NO [verified, IL walk of the built DLL]: generating `SwRenew` cannot start Instantiator's
  class init. The first `ShortcutOn` call is inside the constructor (Apply, ApplyTaskCountHook, Patch, SdRecord, SdSync),
  and none of the other 123 ts3fixes cctors reaches `ShortcutOn`. It only met an init that had already failed.
- The 38-boot queue and the throw-once hook are dropped (never built).
- At 9b02ccdb8 (outer try) the same fault no longer crashed but silently left every fix off with no notice. Fixed now.
- v0.3.7: the tag has no `NativeGate.cs` [verified: git ls-tree; d357412d3 is not in the tag], so no gate, no notice and
  no such throw. A v0.3.7 player with a missing or old asi does not get this crash. Not checked: other asi-mismatch
  effects in v0.3.7, and the published asset against the tag.
- `tools/selftest/nativegate/run.ts`: OK (shape 8, mutants 6/6). `tools/setup/build-fixes.ts` builds (not registered).

### Left
1. Queue, short boots, 4 arms: (a) asi rc1219b + a package without the fix, expect the crash: it must be a build between
   d357412d3 and 9b02ccdb8 (the hits' rc1219n package); 9b02ccdb8 itself does not crash. (b) asi rc1219b + fixed package:
   no crash, log `native gate: ... MOD OFF`, notice shown. (c) no asi + fixed package: same. (d) matching pair: normal
   start, fixes applied. Base on job frb-claims-tied-recskip (queue far-recover-recskip-1227-ea; it needs the agent's
   `patches` call to reproduce (a)). Arm (c): check the harness can run without an asi.
2. Cherry-pick limits54 93824743e and the selftest load commits (git log of C:\ts3wt\npc-item-file-1227: 18671efe3,
   df0f5b3fc, 3b7e17af4, ff78ff9a6, 0f8252f4a, eaf810b53, 16feda97c, eb2450d91, 56ea615c2, a7feb5c04, 213cc702b,
   04870560f). None checked as present; limits54 is not in.
3. Build asi + packages (EA 1.69), builds.json rows, pin, dry run; PLAN.md, fix-ledger, docs/index.md, pre-mortem,
   static review.
4. Open flag window (old brief step 4): not designed. The ilpatch fix stays; it would not have stopped this crash (a
   failed class init fails the second transform too) [inferred].

## Fifth pass (2026-12-27): picks and builds done, queue not written
- Cherry-picked the 12 selftest / gcmark commits (limits54 93824743e was already in). Two selftest.cpp conflicts resolved
  to the picked version, keeping the `--nullip` / `--ilpatch` lines.
- Built from this head (not registered): `native/ts3native/out/ts3native.asi` (+ selftest.exe; `--ilpatch`, `--nullip` pass,
  `--clouded` passed only on the older selftest.exe) with `probe-out/swrenew-scratch/nb.cmd` (CRLF cl lines; build.cmd is LF
  here); `build/ea169/ts3fixes.package` with `TS3_REF_DIR=<main>/game-copy/assemblies-ea169 TS3_BUILD_DIR=build/ea169
  node tools/setup/build-fixes.ts`.
- Next: copy both into the main checkout's game-copy as `*.swrenew-null-1227-ea169`, `tools/builds.ts add` (asi and
  ts3fixes) + `register --lineage`, then the queue.

### Queue design (checked in code, not written)
- Old asi: `ts3native.asi.rc1219b-fold-1218-ea169` (cca7e04d, same bytes as rc1219d; version string rc1219n). Pre-fix
  package: `ts3fixes.package.far-recover-body-1226-ea169` (commit 9daea0fc: has d357412d3, not 9b02ccdb8). Its builds.json
  row and the base job frb-claims-tied-recskip are on branch far-recover-recskip-1227 (b57da53dc); agent
  `ts3agent.package.claims-tied-fix-1223b-ea169`.
- New repro `nativegate-boot` (save "menu", main menu only): accept the dialog, then `patches`.
- A log-only crash arm is NOT possible: queue.ts itself calls `patches` before every scenario (~line 5019, recloudAuto),
  which calls ShortcutOn by reflection and crashes the pre-fix pair. So: arm a with `crashHunt: true` (queue goes on), put
  last; its row reads CRASH = reproduced, PASS = not reproduced. queue.ts has no expected-crash PASS.
- Arm b (old asi + new package): step mustMatch `ts3native gave no answer \(missing, not loaded or older\), MOD OFF`.
- Arm d (new asi + new package): step mustMatch `GoHome\.Run: ok` in `patches` result.applied.
- Every arm: logRequire on the `ts3native <version> ` line (else HOLLOW). The notice has no log line and shows on world load
  only: visual not checked.
- Arm c (no asi) is not possible: the harness allows asi "none" only with ourMods false, which refuses ts3fixes. It takes the
  same kMissing branch as arm b.
- Game time about 4 boots of 3-5 min [estimate].

### Still open
Register, queue + dry run, PLAN.md, fix-ledger, docs/index.md, pre-mortem, static review; design note for the flag window
(a second thread reading 0x100 at 0xE56370 before we clear it).
