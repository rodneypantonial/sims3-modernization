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
