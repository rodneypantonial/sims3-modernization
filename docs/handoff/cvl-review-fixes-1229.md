# cvl-review-fixes-1229 handoff (second agent stopped at the context cap)
Base `bugfix/cvl-r3-1229` @c467cc5c39. Done, pushed at ed7816bcab:
- Mod and ts3native compile (`native/ts3native/build.cmd out-cvlrev1229b`, selftest ok; `tools/setup/build-fixes.ts` with `TS3_REF_DIR=<main checkout>/game-copy/assemblies`).
- Just-null household counts as household for 60 game minutes (`VcHhFresh`).
- `tools/selftest/visitorclear/run.ts` OK, 145 mutants killed, 0 survived.
- `OsAsk` and save-refusal answers, static review, pre-mortem: docs/1024, "Only household Sims keep a lot".
- `played-test.h` has a `bedbegin` case. The rebuild with it FAILED on `gcmark-test.h` line 472 (`g5Windows` assert, unrelated, load-sensitive; the earlier build passed): rerun `build.cmd` once, do not assume the new case passed. Mod package rebuilt OK. Not verified to fail on the old handler by a run.

Open:
1. Register builds `ts3fixes.package|ts3native.asi|ts3native.ini.clouded-visited-lots-1229b` (lineage clouded-lot-visitors), built from the head; stage under the main checkout `game-copy/`.
2. Queue, not started, `"gateBranch": "bugfix/cvl-review-fixes-1229"`. No agent op makes a household-less Sim: add `visitorclear put nohh` in `CloudedVisitorClear.cs` `VcPut` (pick as `townie`, which already refuses household / selected; after `VcMove` call `s.SimDescription.Household.Remove(s.SimDescription)`; test only). Add repros in `tools/harness/repros.json` from `visited-lots-reload-sv` (mark / save / reload / check), wait over 60 game minutes before the lot can clear.
   logRequire: put line `nohh`, `visitor-clear: leave ... via=nohh-fade`, `visitor-clear: lot-out`, `desimsave: held [0-9]+ made [0-9]+ refused 0 `, the `visitorclear check` OK line; logForbid `[Ss]ave (refused|REFUSED)`, `desimsave: .* unsure=`, `clouded-desim: household-touched`. Models: `clouded-visited-lots-1228b.json` (`cvl-reload-1228`). Then dry run.
3. Not run: selftest-all, gate-check, any game run.

## Third agent (stopped at the context cap)
Done:
- `visitorclear put nohh` (CloudedVisitorClear.cs), save-matrix `visitor-check` (fails unless `visitorclear check: OK`); visitorclear selftest OK, 145 mutants killed; save-matrix self-check OK. Mod package built from this source: `build/ts3fixes.package` (`tools/setup/build-fixes.ts`, `TS3_REF_DIR=<main checkout>/game-copy/assemblies`).
- Repro `visited-lots-nohh-sv`, queue `tools/harness/queues/clouded-visited-nohh-1229b.json` (not dry-run). Queues 1228b, natural, nohh already point at the `...-1229b` builds and `gateBranch` of this branch; natural requires `visitor-clear: lot-out`. 1228a untouched.
- nohh repro has NO `visitorclear mark/check`: a household-less Sim has no home or bed, so the mark refuses it (`VK.Hollow`) and a faded Sim has no home to be made at again. So the Sim itself is not verified after the reload. Decide whether that is acceptable, or add an identity check.
- Native run 2 PASSED (`selftest ok`, exit 0, `out-cvlrev1229b`, same source as the head). Native run 1 on 2026-12-29 (load high): `p5fault-test.h:130` (F6, 1500 ms hold against a 1000 ms escalate time, load-sensitive; this branch changes only played.cpp / played-test.h). Earlier run: `gcmark-test.h:472`.

Left: 1) 2) `node tools/builds.ts add` for `build/ts3fixes.package`, `native/ts3native/out-cvlrev1229b/ts3native.asi`, `native/ts3native/ts3native.ini` as `...clouded-visited-lots-1229b` (`--lineage clouded-lot-visitors`), copies under the main checkout `game-copy/`. Until then the three queues name builds that do not exist. 3) Dry-run the three queues (TS3_PROPAGATE=0). 4) Rule review, selftest-all, gate-check, game runs.


## Fourth agent (2026-12-29)
- Sim-loss question settled: no loss against the unmodded game (docs/12387, last section). No product fix.
- Test op `visitorclear id`, control repro visited-lots-nohh-ea-sv, nohh queue now 2 jobs (2bd8532c6b).
- Builds registered and staged: ts3fixes.package / ts3native.asi / ts3native.ini .clouded-visited-lots-1229b (lineage clouded-lot-visitors). Native selftest passed on the first run.
- visitorclear selftest OK (145 mutants killed, 0 survived; `id` op has none), save-matrix self-check ok. Three queues dry-run OK.
Left: rule review, selftest-all, gate-check, game runs (not run).

## Fifth agent (2026-12-29, review findings)
- Fixed: `visitorclear id` alive=/loaded= (1b8af0c933), control with Born and re-cloud off, nohh grace restarts after 60 s without an ask, PLAN.md dates 2027-01-05. visitorclear selftest 158 mutants killed, 0 survived.
- New build ts3fixes.package.clouded-visited-lots-1229c (asi, ini unchanged: 1229b). Three queues repinned.
- loaded=True after reload is [inferred] until the nohh queue runs (docs/51).
Left: rule review, selftest-all, gate-check, game runs.

## Gate build (cvl-child-secondpass-1229)

`ts3fixes.package.cvl-child-secondpass-1229`: lane head build, same source digest as `clouded-visited-lots-1229c`, registered for the gate. Rerun3 keeps its 1229b/1229c pins.
