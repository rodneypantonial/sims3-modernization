# recskip page-in mark (2026-12-20, branch bugfix/recskip-pagein-mark-1220, from cc217e582)

Triage of chain recskip-rec2-1220e (queue clouding-recskip-reconcile2-rerun1-1220-ea), verdict.ts: 1 PASS (playdel), 2 HOLLOW (pickold, fixed).
- pickold / fixed: **our bug**, not the repro. Pagein after pageout: `recskip: pagein lot=0x7D6F0014C9E07310 rc=-6` right after
  `sliced-pagein: flush lot=... why=recskip page-in` / `done ... rc=-21`. g_clReq is cleared only by the managed Done, so the
  §57.9 flush did not help. Fix and pre-mortem: docs/370 §57.11. Same -6 in the save path (RkPageAllOut).
- playdel: PASS.
- Likely also hits recskip-fix3 (census3 branch, same split repro, no fix): expect the same `pagein ... fail=1` there.

Done: native fix (clouded-recskip-ops.inl RkHeldReq, clouded-sliced-ops.inl ClSlRcUnread), selftest asserts in clouded-test.h,
docs/370 §57.11, fix-ledger, PLAN line, rerun queue tools/harness/queues/clouding-recskip-reconcile2-rerun2-1220-ea.json (dry run 0).

Open (in order):
1. EA native build with /DTS3A_TABLE (portable MSVC ea-build.bat), version 0.36.370-rk1220c; register set recskip-pagemark-1220-ea169
   in docs/data/builds.json (ts3fixes / ini / ts3agent = recskip-reconcile2-1220-ea169, only native changes; no agent package change).
2. Repin the rerun2 queue to that set and its native version read-back regex (with regexCases).
3. selftest-all (native selftest covers the new asserts), gate-check --base cc217e582, push dev, chain --after the live tail,
   autoshare dir + chain-autoshare.ts, PR #3 line. Not done here: context limit; no waiter started because the build does not exist yet.
