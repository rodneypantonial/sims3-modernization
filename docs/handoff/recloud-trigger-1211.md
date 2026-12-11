# Handoff: recloud-trigger-1211 (context cap)
Done: code (RecloudTriggerCore.cs, CloudedRecloudTrigger.cs, CbStep call, harness ops), tunable kCloudedRecloudAuto ON in
TUNING_XML, selftest recloudtrigger (25/25 mutants), build compiles (`node tools/setup/build-fixes.ts --tag recloud-trigger-1211`), docs/416, ledger §813.
Left:
1. Register `ts3fixes.recloud-trigger-1211` in builds.json (sha256 of build/ts3fixes.package; copy to game-copy as ts3fixes.package.recloud-trigger-1211).
2. Repro(s) in tools/harness/repros.json + queue `tools/harness/queues/clouded-recloud-trigger-1211.json` (pin asi/ini/agent of the
   1208y set, `"gateBranch": "feature/clouded-recloud-trigger-1211"`, scriptErrorsMax 0, regexCases for every regex): (a) play: `recloud-auto:now`,
   poll `recloud-auto:status` until outs>=1, round trip; (b) household walks near the pending lot: frozen cancel why=household, lot stays live;
   (c) save while pending: save completes, no differs. Read-back `kCloudedRecloudAuto` in "ts3fixes: settings on:". Dry-run; do NOT arm a chain.
3. `gate-check.ts --record-mutation tools/selftest/recloudtrigger/run.ts --killed 25`; selftest-all --changed, then full (background, no cap).
