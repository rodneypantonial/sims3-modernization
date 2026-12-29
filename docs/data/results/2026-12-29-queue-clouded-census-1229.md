# Queue clouded-census-1229 2026-12-29

Tool: `tools/harness/queue.ts` (docs/TESTING.md). Times UTC (PHT in brackets). Rows: `probe-out/queue/clouded-census-1229-2026-12-29.jsonl`.

## 2026-12-29T00:09 UTC, build 9c4785a581, jobs cvl-census-mark-1229, cvl-census-born-1229

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note |
|---|---|---|---|---|---|---|---|---|
| cvl-census-mark-1229 | 00:09 (08:09) | 18.4 | PASS | census-bp-mark: PASS: steps done (no watch) (expected: every kept lot has a reason; the numbers are the result, no limit on them)<br>PASS: repro events fired<br>PASS: no forbidden log lines<br>PASS: 0 new script errors (max 0) | 0 | 1326.8/1245.2/1899.2 -> 1901.7/1823.1/1739.1 | - | timing: invalid (noise high; correctness-only tool ProbeSnap.CallSites); build: asi d63406b13890 ts3native.asi.clouded-visited-lots-1228b/ts3native.asi.clouded-visited-lots-1228c/ts3native.asi.clouded-visited-lots-1228d/ts3native.asi.cvl-census-1229 ts3native 0.36.376-followfold1224b (log ok) [cut: full row in the jsonl] |
| cvl-census-born-1229 | 00:28 (08:28) | 13.8 | **FAIL** | FAIL: patches until [{"path":"cloudedvisitorclear","equals":true}] not met in 600 s: {"wake_su_us_seen_lo":0,"deadrefsweep_p6_items":0,"plumbotfacelistener":true,"fireclip_normal_place":0,"easpread_lots_max_tick_us":0,"vaclistenerpad_padded":0,"portasknohome":false,"vacimportfix_expiry":0,"safespotreuse_mismatches":0,"scopegap_driverless_notownable":4,"idlememo_capped":0,"deadrefdescrev":false,"au [cut: full row in the jsonl] | 1 | 1337.4/1249.2/1897.1 -> 1881.3/1813.3/1713.6 | - | timing: invalid (job FAIL: FAIL: patches until [{"path":"cloudedvisitorclear","equals":true}] not met in 600 s: {"wake_su_us_seen_lo":0,"deadrefswe; noise medium; correctness-only tool ProbeSnap.CallSites) [cut: full row in the jsonl] |

Stopped: cvl-census-born-1229 failed (stopQueueOnFail): FAIL: patches until [{"path":"cloudedvisitorclear","equals":true}] not met in 600 s: {"wake_su_us_seen_lo":0,"deadrefsweep_p6_items":0,"plumbotfacelistener":true,"fireclip_normal_place":0,"easpread_lots_max_tick_us":0,"vaclistenerpad_padded":0,"portasknohome":false,"vacimportfix_expiry":0,"safespotreuse_mismatches":0,"scopegap_driverless_notownable":4,"idlememo_capped":0,"deadrefdescrev":false,"au.
