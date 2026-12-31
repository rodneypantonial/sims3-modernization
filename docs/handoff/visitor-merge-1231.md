# Handoff: visitor lane merge (2026-12-31, branch merge/visitor-clear-1231, NOT gated, NOT run in game)

Merged: dev/bugfix/cvl-setup-homewake-1231 @ 2ac0c1c403 into af42db54e1. EA 1.69 ts3fixes and ts3agent compile; native asi compiles.

Left:
- Merge bugfix/whole-check-budget-1231 @ 9c72543cb6: keep one wrapper (RtCheckWhole) with RtCommitUs(lot.LotId) and the sRtSlow count
  inside, drop RtWhole; fresh check each time; timeout refuses at every caller, NPC cancel returns before it cancels; one log line
  (`caller=` plus limit-us, timeout; check repro patterns); clear sRtSlow at c[kRcOuts]++ (CloudedRecloud.cs); count a route walk out of
  time as a time-out; fix "50 ms" in docs/index.md line 2 and Instantiator.cs kCloudedWholeCheck comment.
- householdexempt FAIL: unlisted sites in CloudedCatchUp*.cs, CloudedRecloudKeep.cs, CloudedResortGuests.cs (files unchanged by the merge;
  check whether af42db54e1 fails the same way).
- hookbodies FAIL: VipRefreshHook.RefreshHook differs from v0.3.5 (check against af42db54e1).
- Native selftest (native/ts3native/build.cmd, over 5 min): rerun; rename error 5 DIAG lines seen.
- Not run: fix-repro-check, repro-wiring --self-check, save-matrix / queue.ts / repro.ts self-checks, mutants.
- Docs/ledger/counter numbers from both sides were unioned; run `node tools/registry.ts check`.
