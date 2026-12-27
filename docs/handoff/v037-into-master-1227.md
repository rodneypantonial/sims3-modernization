# v0.3.7 into master, phase 1 (WIP, 2026-12-27)

Branch merge/v037-into-master-1227: 955fc05bdd + e02d9de6bc (pushed to dev as bugfix/v037-post-release-docs-1226).
All 58 conflicts resolved (no markers left). NOTHING is compiled or tested yet.

## Resolution choices
- Master wins (ours): BurntTileFloor.cs (design 3 BtMemo; release renewal design dropped), gate-check.ts, preflight.ts,
  queue.ts, queue-wiring-selftest.ts, orchestrator-guard.ts, ts3addr-ea169.h, symbol CSVs, selftest-inputs.json (cache: retrace),
  swap-stack-audit.csv, verified-switches.json, index-by-area.md, docs/270, inusesweephh line.
- kCounterSlots = 119131 (release; master 10000).
- TS3NATIVE_VERSION 0.36.377-v037into (check not taken in builds.json). dirwatch.cpp: release comment.
- ini: DeviceListLock kept, release SimNoTexture* added (SimNoTexture=1); clouded-save text = release, says Steam and EA.
- clock_hour: master's `day` plus release `step`/`exact` (kept disabled when day is given).
- Others: both sides. registry-reservations.json: deep union (re-serialized with indent 1: check the diff is not all reformat).

## Left to do, in order
1. BurntTileFloor follow-up: repros.json has release `burnttilefloor-force` (uses expire/read/counter 97945, dropped with
   master's design): remove that repro and any other reference (grep kCBtRenewed, 97945, burnttilefloor-force).
2. repros.json: `moneyfix1214-check` appears twice (see diff, drop the release copy unless it differs on purpose).
3. Switch/tunable before/after proof, master vs merged, over the WHOLE tree (auto-merged files too, not only conflicts):
   ts3native.ini keys, ts3fixes `static ... k* =` bools and tuning XML in build-fixes.ts, ModOn/ShortcutOn defaults in
   Fixes.cs, PatchHandlers default list. Nothing ON on master may be OFF; keep master's ON values.
4. registry.ts check (9688/9691/9694 known); ts3a-raw-addr-check; check ts3addr-ea169.h header count with addr-codemod;
   every new source file in the builds; JSON/TS parse of tools; repro.ts merge needs its selftests (retryStep/rereadVerdict
   vs master's missingSave/onPoll).
5. Build asi, ts3fixes, ts3agent (Steam + EA); fast selftests of touched parts. No TIMING, gate or selftest-all while a
   chain runs. Deleted-on-master queues stay deleted (check `git diff --diff-filter=A 955fc05bdd -- tools/harness` for them).
6. Commit, push to dev. Do not land, register, arm or sync public. Mutant need: open question to Rodney.
