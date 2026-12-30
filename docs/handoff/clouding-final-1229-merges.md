# clouding-final merges, 2026-12-30

Merged on `merge/clouding-final-1229`: born lists 0647ed1fe0 (not proven in game), save-matrix 206a22fd9c and b4f49746d7, recloud stamp 7ca89c3372 (lane gate PASS), p5b tests 2c505f5a99. Code head f57e6d06a0. Not pushed, no gate, no full selftest.

Passed: native build (asi, selftest.exe compile only), agent build, bornensure, bornreview, cloudedhouseboats, cloudedini, frozenpageout, householdexempt, recloud, waitinglocals, oldframes, recloud-frames --self-check, save-matrix --self-check exit 0.

Open:
- hookbodies FAIL: RefTableHook.ItemHook differs from v0.3.5 and no kept body (RefTable.cs, b9614ad66c, came with the stamp lane).
- fix-repro-check 17 FAIL: cloudedrecloudstampshadow/decide missing from the PatchHandlers names list (also missing on 7ca89c3372); born-lists-restart and recloud-commit-sizes rows have regexCases errors.
- 0aca937fbc asi edition preflight is in no merged lane (branch bugfix/othersims-matrix-keepline-1230); eaEditionProblem (2c46926e00) is present.
- Owed repins at package step: hhcleanup-keep-ea-rerun4-1230, hhnull-early-1230-ea, reload-world-1229-ea.
