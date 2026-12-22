# fhalarm-v035-body-1223 handoff

Branch `bugfix/fhalarm-v035-body-1223`, worktree `C:/ts3wt/fhalarm-body-1223`, base 834bfa153 (common ancestor of the narrow, wide, nraas, routedest and epvenue lanes). Source and docs only: nothing compiled, no game run.

## Done
- Step 1: `FhAlarmHook.SimHook_v035` kept in `mods/ts3fixes/src/FarHold.cs`, the `FhAlarmHook.SimHook@v0.3.5` line removed from `tools/selftest/hookbodies/allow.txt`, docs/1021 §5, fix ledger, PLAN.md.

## Open, in this order
1. Merge this branch into narrow (`C:/ts3wt/fcbt-1222`, `feature/far-take-child-beeper-build-1222`, 23f4ab690) and push. Its slot fcbt3 checks HEAD at start and again in the `--go` child before the selftest [verified in fcbt3-all.cjs], so it stops by itself. Check fcbt3-all.out first: if it took its turn, leave the worktree alone.
2. Merge into nraas (`C:/ts3wt/nraas-careers-repro-1222`, `feature/nraas-careers-repro-1222`, 4fbae2385); slot nraascb2 has stopped. The old slot did not push this branch.
3. Wide (`C:/ts3wt/fcbt-wide-1222`, `feature/far-take-child-beeper-wide-1222`, cb10de290): slot fcbtwide3 took its turn 2026-12-22T18:32:09Z. Touch it only after fcbtwide3-all.out shows STOP or PIPELINE END.
4. New EA 1.69 ts3fixes packages (new names) for narrow and wide, builds.json rows in each lane's own lineage, queue pins; nraas pins the new wide package. No agent rebuild.
5. `node tools/selftest/ssremap/run.ts --dll <new Ts3Fixes.dll> --old <v0.3.5 EA Ts3Fixes.dll>`: this is the only check that the real IL checksum equals v0.3.5 and that no other method shares it (SsRemap refuses a shared sum). Other hooks may have the same shape, so run it before calling the frame landing proven. The v0.3.5 package is `ts3fixes.package.v035-final7-1215-ea169` (78e88cc97f3c).
6. Per lane: hookbodies exit 0, `queue.ts --dry-run` exit 0, and no UNLISTED selftest file (`node tools/selftest-all.ts --list --changed` form with the slot's base; UNLISTED stopped routedest2 despite 0 FAIL).
7. New slots fcbtwide4, fcbt4, nraascb3 from the old .cjs files. Order: fcbt3 > epvenue4 > routedest3 > fcbtwide4 > fcbt4 > nraascb3. All three put `routedest3` in LIST and name it in the file, else they and routedest3 wait for each other forever. busy(): a waiting `-all.cjs` blocks us when it is in LIST or when its file does not name us, so LIST = every earlier slot, and each file's header names the later slots. The self-name regex is written `fcbtwide[3]` so that a file does not match itself; adapt it. Check with `--probe` and `--chains`, start through detach.ts with a relative path as epvenue4, no commits in a worktree afterwards.

routedest and epvenue get the fix by merging this branch before the fold; do not touch them.

## Not proven
No live save with a frame asleep in SimHook has been seen.
