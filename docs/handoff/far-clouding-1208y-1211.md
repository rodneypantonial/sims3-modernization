# Handoff: far-clouding-1208y-1211 (2026-12-11, second stop at the context cap)

Branch `feature/far-clouding-1208y-1211` (pushed to dev at 45e4aa05c; later commits local until the next push).
Brief: docs/410 far-stack-reuse §4.2, §4.3, §6 S1/S2, §8 Q1 (dev `docs/far-clouding-merge-1210` @2109d329a). Note: this branch now
also holds docs/410-clouded-test-speed.md (merged from feature/test-speed-1211): two docs share number 410, the merger renumbers.

## Done
- S1 gate truth + S2 save keep code, selftests (see 45e4aa05c message). Pushed.
- de09ce2a5: docs/51 §803 written (I-803-1..4), registry row 6247-6248 filled, version 0.36.341-cc1208y (native code unchanged).
- 6b5cb144f: merged feature/test-speed-1211 (per-world rewind snapshots, independentJobs, `queue.ts --dry-run` reachability)
  so the new queues can use them; queue.ts / queue-rewind.ts / reach-check.ts self-checks ok.
- Build started at low priority (scratch script: native\ts3native\build.cmd out-1208y, build-fixes.ts, build-agent.ts);
  check `native/ts3native/out-1208y/ts3native.asi`, `build/ts3fixes.package`, `build/ts3agent.package` exist and are newer than 6b5cb144f's
  commit time; if not, rebuild (`start /low`).
- WIP queues (generated, NOT dry-run, repros missing): tools/harness/queues/clouded-far-gate-1208y.json (3),
  clouded-desim-save-1208y.json (2), far-rh-l1-1210-1208y.json (3), clouded-careers-settle-1208y.json (5),
  clouded-savematrix-1208y.json (6).

## Found bug (must fix before any far run)
FarTake.cs farstate line is now `far state on=True gate=<name> save-keep=<b> kept=<n> offered=...`; 10 repro mustMatch regexes
and the far-rh-l1 queue regexCases still expect `far state on=True offered=` -> every desimfar / tpgate-far / farrhl1 repro FAILs.
The generator's `T()` rewrites them (regex form and literal cases).

## Left (in order)
1. Fix the generator `docs/handoff/far-clouding-1208y-1211-gen.cjs` (run: `node <it> <worktree>`): it re-serializes repros.json
   (2-space JSON, LF, but some entries compact: +2760/-953 lines). Instead apply `T()` to the raw text and insert the 4 new repros
   (clouded-desimfar-save-bp, -quitsave-bp, -travel-bp, -oldsave-bp) as pretty text before the final `\n]\n`. Queues are fine to rewrite.
   Then delete the .cjs from docs/handoff (or move it to tools/ if kept).
2. Copy builds to game-copy as `*.clouded-cost-1208y` (asi from out-1208y, ini = native/ts3native/ts3native.ini, build/ts3fixes.package,
   build/ts3agent.package); `node tools/builds.ts add` each (name `<kind>.clouded-cost-1208y`), then `builds.ts check` each.
3. `node tools/harness/queue.ts <q> --dry-run` for all 5 (reachability must pass; Baseline-BP must exist for bp-sm-oldsave).
4. Chain probe-out/queue/backlog/25-clouded-1208y.sh in the MAIN checkout's probe-out (gitignored), modelled on
   20-clouded-1208x3.sh: QUEUED=<epoch now>; wait for ` chain clouded-1208x3 END` in chain-clouded-1208x3-sh.log written after QUEUED,
   then `busy` loop; WA = this worktree; SET=clouded-cost-1208y; QS = the 5 queues (far-gate first). Not started.
5. PLAN.md line + docs/index.md (410 far-stack line if missing; §803), registry ok.
6. `node tools/selftest-all.ts --changed`, then one full locked run (no tail pipe); native selftest; commit; push to dev with
   `git -c credential.helper= -c credential.helper='!f() { echo username=x-access-token; echo "password=$PERSONAL_GITHUB_TOKEN"; }; f' push dev feature/far-clouding-1208y-1211`.
