# Handoff: re-cloud route refusals (2026-12-13)
Built on dev merge/integration-1212e @7d3a8240c: docs/416 §8. The recloudtrigger selftest passes, 153 mutants killed. Steam compile ok (`TS3_REF_DIR` = game-copy/assemblies).
Left to do:
1. `node tools/selftest-all.ts --changed` at low priority after the selftest lock is free, then gate-check with the mutation record.
2. Set the commit in the last fix-ledger row; fold, build registration and repin belong to the merger (the queue still pins integration-1212d).
3. A variant with kCloudedRecloudRouteCross on, then compare the `recloud-auto: sum` lines.
4. Rabbit-hole workers in `RtNpcHold`: design in docs/416 §8, not built.
