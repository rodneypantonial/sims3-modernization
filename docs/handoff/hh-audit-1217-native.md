# Handoff: bugfix/hh-audit-1217-native (household-exemption REMOVE, native side)

Builder hit its context cap after reading; NO code edited yet. Rows: the native rows TSV of the audit (15 rows).

## Decisions made (from reading the code)
- Scope plumbing: native scope comes from ts3fixes `KdScopeOp(why)` (UserDiag op 10 -> 1, 11 -> 2, 13 -> 3). Once the
  managed lane (bugfix/hh-audit-1217-ufwhy) feeds `kdWhy` from `UfWhyCut` (UfWhyBody minus the IsPlayerSim line),
  unseen household = scope 2 and seen household = scope 3 (SeenNpc). Scope 1 then = unknown / gone / not live only.
- plandeadline.cpp KdExempt / KdCeilUs: no native edit needed for household (managed scope does it). ask: should
  unknown scope 0/1 lose the cut exemption or get KdSeenNpcCeilMs (2 s) instead of KdSeenCeilMs (10 s)? Left.
- ts3native.cpp ArOwnGateOk: planned `if (KdScopePeek(handle) != 3) return true;` (worker = game's own IC, exact;
  only the seen-NPC refusal stays), dropping `|| !HhExempt(true)`; update selftest.cpp ~1289-1335 (Kinds own-gate
  asserts + HouseholdToo block).
- doorshare-core.h DsMayTake: drop `scope`, `household` params and the DS_NO_SCOPE line (/W4 /WX: unused params fail);
  doorshare.cpp:164-166 drop hhOk; doorshare-test.h:106-114 drop the 4th/5th args, delete :111-112; :194-205 replace the
  s=0..1 loop + `c.household = 1` case by `t_hcScope = 0` take at 500 (hit 2) so DsCheckDue phase and later absolute
  hit counts stay; doorshare-host-test.cpp:80 drop HhExempt stub. ask: DS_NO_COMMAND (selected Sim's command always
  live) left.
- hostcalls.cpp:352 `npc = (xm == 1 || xm == 3)`; :353 exempt counter dead; asklent-test.h:300-328 expect memo hits.
- fglprof.cpp:413 drop `&& (g_fglMemoHhTest || !HhExempt(true))`; drop g_fglMemoHhTest (:280, fglprof-stub-test.h:332,421).
- plancand-rule.h PccScopeCuttable -> true (ask: "never on cuts"); plancand-test.h:15,17.
- routespeed.cpp NmScopeOk -> true; routespeed-test.h:121-125. worldpre.cpp WxScopeOk -> true; worldpre-test.h:294-305.

## Untouched rows: all 15.
Build: native/ts3native/build.cmd <WT>/build/native, then selftest.exe (timing asserts may flake: rerun once).

## Session 2 (2026-12-17, stopped at ~110k context): 5 of 9 REMOVE rows edited, NOT BUILT yet
Lane head f9647bff9e (ufwhy) merged in (22b71d5e43). Edited (uncompiled, untested):
- doorshare-core.h DsMayTake(bits, simLo, simHi, kind): scope/household params, DS_NO_SCOPE and DS_NO_COMMAND lines gone
  (enum slots kept for the counter layout); doorshare.cpp hhOk gone, DoorShareHousehold dead (read + logged only);
  doorshare-host-test.cpp HhExempt stub gone; doorshare-test.h :106-114 + :194-205 rewritten (hits 2 at 500 scope 0,
  hits 3 at 600 scope 1 + DS_C_COMMAND; later absolute hit counts unchanged).
- hostcalls.cpp DoorMemoX: npc var + doorgen.exempt increment gone; asklent-test.h :294-330 rewritten (all 5 scopes hit,
  stale case forces the re-ask with g_dmxSelf = g_dmxEvery - 1).
- fglprof.cpp :413 memo answers without HhExempt; g_fglMemoHhTest + its 2 stub-test lines gone; log text trimmed.
- plancand-rule.h PccScopeCuttable = scope 0..3; plancand-test.h :14-17 updated.
- NOTE: sed -i turned fglprof.cpp / fglprof-stub-test.h line endings to LF (git diff is small; fine for MSVC).

## Still to do (in order)
1. routespeed.cpp NmScopeOk -> drop the scope test (keep g_nmAll var or remove; :185 read, :202 log text, comment :30-33);
   routespeed-test.h :121-125 expect a served answer (nmScopeMiss unchanged, g_nmFakeRuns stays 7).
2. worldpre.cpp WxScopeOk :168-173 -> true; worldpre-test.h :294-305 expect table taken for scope 0/1.
3. ts3native.cpp ArOwnGateOk (~:6298): `if (KdScopePeek(handle) != 3) return true;` style per plan above (only seen-NPC
   refusal stays?) - re-read; selftest.cpp ~1289-1335 asserts.
4. plandeadline.cpp:118 KdExempt: orchestrator decision = unknown scope (0) loses the exemption:
   `kdExMode == 1 && !j->uf && (j->kdScope == 1 || j->kdScope == 3)`; fix comment :108-113; check selftest Kd asserts.
5. build: native/ts3native/build.cmd <WT>/build/native; run selftest.exe (+ doorshare host test); fix asserts.
6. mutants on changed code only -> gate-check --record-mutation; version bump with read-back regex + regexCases;
   builds.json; docs/1024 rows; commit, push dev, merge into bugfix/household-exemption-audit-1217, push lane.
