# Handoff: fold merge/clouded-cost-1208w (2026-12-10)

Worktree `.claude/worktrees/merge-clouded-cost-1208w` (game-copy junction made), branch `merge/clouded-cost-1208w` off `merge/clouded-cost-1208v` 9c37a9972, pushed to dev. Clouding all ON (memory clouding-all-on-1210). The 1208v chain runs from the main checkout: do not touch the main checkout, the game or its queues.

## Done
- master merged in (selftest lock, `--changed`, orchestrator guard fix).
- Merged, all worktrees removed by `agent-merge.cjs finish` (exit 0 each):
  native-reentry-gate2 774e0e596, coop-eggs-catchup efcd62a88, mod-guard 3c1161876 (M ON, G1/G2 OFF, checked in Instantiator), catchup-cost 716d13a85, frozen-pageout-gaps 04b902296, quit-cancel-stone-pair c22ed7ee4, native-defer-repro 9ff345575.
- HELD, not merged: feature/far-rh-l1-1210 (late input after its hand-back fix).
- Conflicts resolved by hand:
  - coop eggs ported onto the resumable catch-up run (`CxJob.Coops` / `ProdCalls` kept across slices, `a.Owner` for every alarm, `CeTail` on the end line, producer count in the `s2` loop of `CloudedCore.CatchUpStep`);
  - `CloudedBorn` page-in keeps `MgTombPageIn` and the catch-up delegates; `SaveTravelHook` keeps the quit-cancel flush and `sRcSaving` hold plus `CxDrainAll("travel")`;
  - `FpoReset` keeps the kill lists and `MgReset()`; the re-cloud slice keeps `sMgOwn--` and the O4 snapshot;
  - docs/405: the native-defer repro section is renumbered §6 -> §8 (§6 audit and §7 gate came from gate2), with its index and PLAN refs.
- Selftests updated: the cloudedcensus mutant anchor, the frozenpageout reset pin, two nevforce harness sites in householdexempt/sites.json, the savecomplete travel regex. cloudedcensus (178/178 mutants), householdexempt, frozenpageout and modguard give 0 FAIL. ts3fixes compiles.
- Native version `0.36.337-cc1208w` (ts3native.cpp; earlier lines kept as `// was`).
- Registry: the fixes-6206 row copied from the main checkout. Fix-ledger rows added for catchup-cost, gate2, coop-eggs, frozen-pageout-gaps and quit-cancel.

## Gate (by hand; gate-check.ts is only on dev feature/gate-check-1210)
The scratch run of gate-check.ts `--no-stamp` failed every input on stamps that did not exist yet when the lanes were built: no `probe-out/selftest/<tree>.json`, no `probe-out/mutation` records. By hand:
- The handoffs report selftest and mutant results (catchup-cost 169/169, coop 165/165, quit-cancel and frozen-pageout with mutants).
- Each design doc has a pre-mortem and a static review.
- Builds are registered, and the queues were dry-run green per the handoffs.
- Gaps:
  - frozen-pageout-gaps: its selftest-all showed 1 FAIL, farsimshells; the lane says it existed before. Confirm on the fold's full run.
  - native-defer-repro: harness only. No pre-mortem, no selftest report.
  - coop-eggs and quit-cancel: no build row named after the branch (coop uses `ts3fixes.coop-eggs-1210`).

## Left to do (next agent, Sonnet OK)
1. Build the set from the fold head on a clean tree:
   - `native/ts3native/build.cmd` (runs the native selftest);
   - `node tools/setup/build-fixes.ts --tag clouded-cost-1208w`;
   - `node tools/harness/build-agent.ts`.
   Stage asi, ini, ts3fixes and ts3agent into `game-copy/*.clouded-cost-1208w` as 1208v did (see the 1208v rows in docs/data/builds.json). Register them and run `node tools/builds.ts check` on each.
2. Repin to 1208w as `*-1208w.json`, with `regexCases` for the version read-backs (`^ts3native 0\.36\.337-cc1208w `):
   - the lane queues: clouded-nevgate-1210, clouded-catchup-coopeggs-1210, clouded-modguard-m-1210, clouded-catchup-cost-1210, the frozen-pageout queue(s) x2, quit-cancel-1210, clouded-native-defer-1210 (drop its pinReason; the agent comes from the set);
   - the 1208v world queues (see `probe-out/queue/chain-clouded-1208v.sh`).
   Dry-run every queue.
3. Run one full LOCKED `node tools/selftest-all.ts`, then the native selftest.
4. Write `probe-out/queue/chain-clouded-1208w.sh`, modelled on the 1208v chain: cleanup gate first; lanes nevgate, coopeggs, modguard-m, catchup-cost, frozen-pageout x2, quit-cancel, native-defer; then the world chain. Do not start it.
5. Commit with `Assisted with AI` plus the Claude-Session line, then push to dev with the personal-token helper (memory dev-push-personal-token).
