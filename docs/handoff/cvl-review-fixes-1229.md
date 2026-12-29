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
