# Handoff: gapa2 protestpage HOLLOW + holidaylights FAIL (clouding-gap-a2-rerun3-1219)

Branch bugfix/gapa2-protest-lights4-1220 from dev bugfix/gapa2-timestatue-1220 @432e3fe13, worktree C:\ts3wt\gapa2-protest-lights4-1220 (game-copy junction made).
Logs: C:\ts3wt\gapa2-protest-lights2-1219\probe-out\queue\clouding-gap-a2-rerun3-1219-2026-12-19-gapa2-{holidaylights-2011,protestpage-2019}-ts3native.log and the job .log files.
Triage only so far; NO code changed, no build, no queue, no commit beyond this note. Stopped at the context cap.

## holidaylights: harness bug (until regex), the fix path worked
- Job log 34-36: `gapa2-lights-set` answered `gapa2: lights-set ok lot=0xF59000345CBEA780 recorded=1` on the first home (no household cancel, no other home tried);
  log_match answered `log_match: cloudedborn: gapa2: lights-set ok lot=0xF59000345CBEA780 recorded=1`; FAIL because the until regex wants
  `^log_match: ts3fixes: cloudedborn: ...`. log_match drops the `ts3fixes: ` prefix (ts3native.log 3893 has it). The out/in events never ran because the step failed.
- Fix: tools/harness/repros.json (entry with lights-set, ~line 296364 until.matches and ~296370 mustMatch) to
  `^log_match: (?:ts3fixes: )?cloudedborn: gapa2: lights-set ok lot=0x[0-9A-F]{16} recorded=1$`; regexCases: add the real line above as match,
  keep `... recorded=0` as noMatch. 6 other `^log_match: ` patterns in repros.json have no prefix: same convention.

## protestpage: hollow repro, cause = the test-only pin was lost
- ts3native 3368 `gapa2: protest created=1 lot=0x6C11003475C24E60`, then at once 3373 `sliced-pagein: begin` / 3378 `born pagein-native ... left=9`;
  no managed `pagein ... why=` line (sliced path, SpiWantLot does not log its why). Fill is held (repro step 7 hold, never unheld), so the
  must-load scan (CloudedBorn.cs ~2792 `must-load:` via SpiWantLot) is the likely taker [inferred].
- rerun1 build 55703f334 had a test-only pin that covered exactly this ("the must-load scan pages the lot in as soon as the situation exists;
  ends at the protest hook"); rerun1 log 3736 `gapa2: unpin ... why=protest start born=1` then `protest lot ... paged=1`. The pin is NOT in
  e84a910a5 nor in 432e3fe13 (git log -S Ga2Pin empty on 432e3fe13).
- Fix (mod code, EA 1.69 build): port from 55703f334: CloudedGapsA2.cs sGa2Pin/Ga2Pinned/Ga2Held/Ga2Pin/Ga2Unpin + ops `gapa2-pin:`/`gapa2-unpin`,
  `sGa2Pin = target.LotId` in Ga2Protest (line 149 there); CloudedBorn.cs CbBackedOff `|| Ga2Held(id)` and the fill scan `|| Ga2Held(id)`;
  CatchupTimed.cs before TlPage: `if (sGa2Pin != 0 && Target != null && Target.LotId == sGa2Pin) DiagLine("cloudedborn: " + Ga2Unpin("protest start"));`.
  Check whether the timestatue lane (432e3fe13) still needs the CloudedTimeStatue.cs unpin lines (55703f334:CloudedTimeStatue.cs 55, 256).
  Pin only on non-household community lots (Ga2Pinned), unknown scope never pinned. Also add a must-load `continue` for Ga2Held if CbBackedOff is not checked there.
- Then: TS3_REF_DIR=game-copy/assemblies-ea169 build, builds.ts add, refs-resolve-check; queue clouding-gap-a2-rerun4-1220.json (2 jobs, gateBranch this lane),
  fix-ledger, docs/403 entry, regexCases (`gapa2: unpin lot=... why=protest start born=1`), until.progress, dry run; selftest-all, gate-check, push, chain (brief steps).
