# Handoff: queue archive (bugfix/queue-archive-1212, from b8a48ca05)

WIP, NOT ready to merge. Decisions of 2026-12-12: superseded EA sets and replaced Steam queues to queues/archive/, the 1211 EA sets to queues/lenovo/, old builds without a replacement as class D with their open repros listed.

Done: git mv of all A, B, D, EA and L queues, README in both folders, docs/data/queue-archive-1212.md (class and proof), docs/data/open-questions-archive-1212.md.

Left:
1. Repair class C: clouded-1208v-rerun1-1210-1208x3 (1 reach error), ea-pins-keep-1211-1208zf, ea-identity-keep-1211-1208zf, clouded-smoke-ea-half-1208zf, clouded-sweep-a-1208zf (regexCases; the backlog names them), fold-smoke-1211 (superseded pin + regexCases; tools/harness/queue-wiring-selftest.ts reads it). Not dry-run after this commit.
2. Selftests that read moved files: tools/selftest/frozenpageout/run.ts line 57 (clouded-frozen-pageout-s4-1210), tools/selftest/modguard/run.ts line 56 (clouded-modguard-g/m-1210). Point them at archive/.
3. tools/public-strip.json names clouded-integ-1205d2, clouded-integ-1205d3, pagein-extra-fx-rerun1-1206 by file name: correct the paths, and check that the strip rules cover archive/ and lenovo/.
4. gate-check.ts: a WARN line with count and names of queues/lenovo/*.json ("not checked on this machine"); needs a real mutation run. Read in the code: the queue selection uses a non-recursive ls-tree and a [^/]+ pattern, so it ignores both subfolders.
5. Not checked: verdict.ts loadQueueJson, status.ts runOfLog and triage-pack.ts look only in queues/ (old results of archived queues then have no job definition); cleanup.ts no longer sees pins of archived queues, so their packages may be cleaned; fix-repro-check.ts and world-coverage.ts read the folder flat and may lose coverage rows (docs/data/world-coverage.json names 10 of the queues). docs/index.md lines for the two new data files.
6. PLAN.md and docs still name old paths.

Moved to lenovo/ (old path to new path):
- tools/harness/queues/ea-identity-keep-1211.json to tools/harness/queues/lenovo/ea-identity-keep-1211.json
- tools/harness/queues/ea-idkeep-china-rerun2-1211.json to tools/harness/queues/lenovo/ea-idkeep-china-rerun2-1211.json
- tools/harness/queues/ea-idkeep-france-rerun1-1211.json to tools/harness/queues/lenovo/ea-idkeep-france-rerun1-1211.json
- tools/harness/queues/ea-idkeep-france-rerun2-1211.json to tools/harness/queues/lenovo/ea-idkeep-france-rerun2-1211.json
- tools/harness/queues/ea-idkeep-france-rerun3-1211.json to tools/harness/queues/lenovo/ea-idkeep-france-rerun3-1211.json
- tools/harness/queues/ea-pins-keep-1211.json to tools/harness/queues/lenovo/ea-pins-keep-1211.json
- tools/harness/queues/ea-pins-recloud-1211.json to tools/harness/queues/lenovo/ea-pins-recloud-1211.json
- tools/harness/queues/ea-save-barrier-matrix-1211.json to tools/harness/queues/lenovo/ea-save-barrier-matrix-1211.json
- tools/harness/queues/ea-stone-keep-1211.json to tools/harness/queues/lenovo/ea-stone-keep-1211.json
- tools/harness/queues/ea-stone-keep-r1-1211.json to tools/harness/queues/lenovo/ea-stone-keep-r1-1211.json

Moved to archive/ (same file name, EA queues):
- tools/harness/queues/clouded-alarmcarry-store-1209-ea.json to tools/harness/queues/archive/clouded-alarmcarry-store-1209-ea.json
- tools/harness/queues/clouded-alarmcarry-store-fix2-1209-ea.json to tools/harness/queues/archive/clouded-alarmcarry-store-fix2-1209-ea.json
- tools/harness/queues/clouded-alarmcarry-store-fix2-rerun1-1209-ea.json to tools/harness/queues/archive/clouded-alarmcarry-store-fix2-rerun1-1209-ea.json
- tools/harness/queues/clouded-alarmcarry-store-fix3-1209-ea.json to tools/harness/queues/archive/clouded-alarmcarry-store-fix3-1209-ea.json
- tools/harness/queues/clouded-alarmcarry-store-fix4-1209-ea.json to tools/harness/queues/archive/clouded-alarmcarry-store-fix4-1209-ea.json
- tools/harness/queues/clouded-saveload-rv-1208-ea.json to tools/harness/queues/archive/clouded-saveload-rv-1208-ea.json
- tools/harness/queues/clouded-saveload-rv-1208l-ea.json to tools/harness/queues/archive/clouded-saveload-rv-1208l-ea.json
- tools/harness/queues/clouded-saveload-rv-1208l-sp-ea.json to tools/harness/queues/archive/clouded-saveload-rv-1208l-sp-ea.json
- tools/harness/queues/clouded-saveload-rv-slice-1208-ea.json to tools/harness/queues/archive/clouded-saveload-rv-slice-1208-ea.json
- tools/harness/queues/clouded-sweep-sv-1208-ea.json to tools/harness/queues/archive/clouded-sweep-sv-1208-ea.json
- tools/harness/queues/ea-1208w-fold-france-rerun1-1211.json to tools/harness/queues/archive/ea-1208w-fold-france-rerun1-1211.json
- tools/harness/queues/ea-1208w-fold-france-rerun2-1211.json to tools/harness/queues/archive/ea-1208w-fold-france-rerun2-1211.json
- tools/harness/queues/ea-1208w-fold-france-rerun3-1211.json to tools/harness/queues/archive/ea-1208w-fold-france-rerun3-1211.json
- tools/harness/queues/ea-1208w-fold-hbdock-rerun1-1211.json to tools/harness/queues/archive/ea-1208w-fold-hbdock-rerun1-1211.json
- tools/harness/queues/ea-1208w-fold-quitstone-rerun1-1211.json to tools/harness/queues/archive/ea-1208w-fold-quitstone-rerun1-1211.json
- tools/harness/queues/ea-1208w-fold-quitstone-rerun2-1211.json to tools/harness/queues/archive/ea-1208w-fold-quitstone-rerun2-1211.json
- tools/harness/queues/ea-1208w-fold-rerun1-1210.json to tools/harness/queues/archive/ea-1208w-fold-rerun1-1210.json
- tools/harness/queues/ea-1208w-fold-rerun2-1211.json to tools/harness/queues/archive/ea-1208w-fold-rerun2-1211.json
- tools/harness/queues/ea-1208w-fold-rerun3-1211.json to tools/harness/queues/archive/ea-1208w-fold-rerun3-1211.json
- tools/harness/queues/ea-1208w-proof-1210.json to tools/harness/queues/archive/ea-1208w-proof-1210.json
- tools/harness/queues/ea-arrdefer-proof-1210.json to tools/harness/queues/archive/ea-arrdefer-proof-1210.json
- tools/harness/queues/ea-china-defer-rerun1-1210.json to tools/harness/queues/archive/ea-china-defer-rerun1-1210.json
- tools/harness/queues/ea-france-rc7-rerun1-1210.json to tools/harness/queues/archive/ea-france-rc7-rerun1-1210.json
- tools/harness/queues/ea-hbdock-pose-rerun1-1210.json to tools/harness/queues/archive/ea-hbdock-pose-rerun1-1210.json
- tools/harness/queues/ea-hbdock-rerun-1210.json to tools/harness/queues/archive/ea-hbdock-rerun-1210.json
- tools/harness/queues/ea-hbdock-rerun2-1210.json to tools/harness/queues/archive/ea-hbdock-rerun2-1210.json
- tools/harness/queues/ea-natdefer-proof-1210.json to tools/harness/queues/archive/ea-natdefer-proof-1210.json
- tools/harness/queues/ea-quitdiag-1210.json to tools/harness/queues/archive/ea-quitdiag-1210.json
- tools/harness/queues/ea-quitstone-rerun1-1210.json to tools/harness/queues/archive/ea-quitstone-rerun1-1210.json
- tools/harness/queues/ea-tb-kept-rerun1-1210.json to tools/harness/queues/archive/ea-tb-kept-rerun1-1210.json
- tools/harness/queues/world-census-ep-1208l-sp-fix2-ea.json to tools/harness/queues/archive/world-census-ep-1208l-sp-fix2-ea.json
- tools/harness/queues/world-census-ep-1208l-sp-fix2-ea-rerun1-1209.json to tools/harness/queues/archive/world-census-ep-1208l-sp-fix2-ea-rerun1-1209.json
- tools/harness/queues/world-census-ep-fix2c-rerun-1209-ea.json to tools/harness/queues/archive/world-census-ep-fix2c-rerun-1209-ea.json
- tools/harness/queues/world-census-ep-fix2d-1209-ea.json to tools/harness/queues/archive/world-census-ep-fix2d-1209-ea.json
- tools/harness/queues/world-census-ep-fix2e-1209-ea.json to tools/harness/queues/archive/world-census-ep-fix2e-1209-ea.json
- tools/harness/queues/world-census-store-1208-ea.json to tools/harness/queues/archive/world-census-store-1208-ea.json
- tools/harness/queues/world-census-store-1208l-ea.json to tools/harness/queues/archive/world-census-store-1208l-ea.json
- tools/harness/queues/world-census-store-1208l-sp-ea.json to tools/harness/queues/archive/world-census-store-1208l-sp-ea.json
- tools/harness/queues/world-census-store-1208l-sp-ea-rerun1-1209.json to tools/harness/queues/archive/world-census-store-1208l-sp-ea-rerun1-1209.json
- tools/harness/queues/world-census-store-slack-1208-ea.json to tools/harness/queues/archive/world-census-store-slack-1208-ea.json
- tools/harness/queues/world-census-store-slice-1208-ea.json to tools/harness/queues/archive/world-census-store-slice-1208-ea.json
- tools/harness/queues/world-census-store-sweeps-rerun1-1209-ea.json to tools/harness/queues/archive/world-census-store-sweeps-rerun1-1209-ea.json
- tools/harness/queues/world-egypt-china-fix2j-1210-ea.json to tools/harness/queues/archive/world-egypt-china-fix2j-1210-ea.json
- tools/harness/queues/world-ep-fix2f-all-1209-ea.json to tools/harness/queues/archive/world-ep-fix2f-all-1209-ea.json
- tools/harness/queues/world-ep-fix2g-rerun-1209-ea.json to tools/harness/queues/archive/world-ep-fix2g-rerun-1209-ea.json
- tools/harness/queues/world-ep-fix2l-1210-ea.json to tools/harness/queues/archive/world-ep-fix2l-1210-ea.json
- tools/harness/queues/world-gaps-ep-fix2e-1209-ea.json to tools/harness/queues/archive/world-gaps-ep-fix2e-1209-ea.json
- tools/harness/queues/world-roundtrip-ep3-fix2e-1209-ea.json to tools/harness/queues/archive/world-roundtrip-ep3-fix2e-1209-ea.json
- tools/harness/queues/world-steamside-1208t-ea.json to tools/harness/queues/archive/world-steamside-1208t-ea.json
- tools/harness/queues/world-steamside-1208t-rerun-ea.json to tools/harness/queues/archive/world-steamside-1208t-rerun-ea.json
- tools/harness/queues/world-su-station-fix2h-1209-ea.json to tools/harness/queues/archive/world-su-station-fix2h-1209-ea.json
- tools/harness/queues/world-su-station-fix2k-1210-ea.json to tools/harness/queues/archive/world-su-station-fix2k-1210-ea.json
