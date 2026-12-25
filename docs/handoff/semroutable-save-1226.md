# semroutable-save-1226: handoff (work done, 2026-12-26)

Branch `bugfix/semroutable-save-1226` from 489dc1f45. Not pushed, not merged, no game run, no gate, no build registered. Cause inferred (docs/1016 last section).

- Done: fix + kept v0.3.6 bodies; `waitinglocals`, `savestackglue`, `hookbodies` pass (123 no-sleep proofs not re-verified in `waitinglocals`: no callgraph index in the worktree). Build for tests: `TS3_REF_DIR=<main checkout>/game-copy/assemblies`.
- Open: `UfPre`/`UfArrive` lines in known-offenders.txt are stale (tool says `ok`); left as asked.
- Open: base 489dc1f45 has a stale generated `CheckLiveMap.cs` (a build adds `case "spotwaithold"`); not committed here.
- Open: selftest-all, gate-check, `ssremap --dll --old` not run.

## Gate preparation (2026-12-26, second agent, stopped at the context cap)

Done:
- Merged bugfix/safespot-savefail-1226 @1cdf536bb (commit 4501f0c83).
- `RoutableCheck` / `SemRoutable` hold the verdict key as plain numbers (`KeyParts` / `KeyFrom`, FewerPlans.cs): no `RouteProfile`, no `VerdictKey` in the waiting frame. `RouteProfile` was a struct already at b2125439b~1 (the fault there was the `SpotVerdicts` class). That the save writer accepts a struct of ours rests on a static read only (docs/51 I-873-2), no run.
- Minors: `SemLot.Serial` (a replaced lot memo gets no old cost, seed hit, seed failure or full-call goal) and `SpotVerdicts.Serial` instead of `Created`.
- Compiles (`tools/setup/build-fixes.ts`, `TS3_REF_DIR=<main checkout>/game-copy/assemblies`, exit 0). No selftest run on this head, not registered.

Open, in order:
1. `waitinglocals` (note: the tool passes structs of ours, so it does not guard the change above), `savestackglue`, `hookbodies`, `ssremap`, other covering selftests.
2. EA 1.69 fixes package in docs/data/builds.json (commit, srcDigest, lineage); commit generated files.
3. `node tools/selftest/ssremap/run.ts --dll <new> --old <v0.3.6 Ts3Fixes.dll> --tag v036`, same for v0.3.5. A non-matching body is a blocker.
4. Queue `tools/harness/queues/semroutable-save-1226-ea.json` (jobs of safespot-savefail-1226-ea.json, new save names, `savefail-wait` required, `savefail_ours` 0, no waiting Sim = HOLLOW); test-audit.ts.
5. PLAN.md line, fix-ledger row, pre-mortem and static review in docs/1016, docs/index.md lines ("cause inferred until a run proves it"). The docs/1016 last section still says frames hold "structs": update it.

## Tests, build, old saves (2026-12-26, third agent)

Head built: e5949deee. No code change.

- `waitinglocals` pass (run with a temporary game-copy junction, so the callgraph proofs were re-verified; junction removed), `savestackglue` PASS 495, `hookbodies` PASS against v0.3.5 and `--base=v0.3.6`, `owprobe` ok. selftest-all and gate-check not run.
- Review of 858fd9c00..e5949deee: waiting frames hold plain numbers and engine types, the key is taken before the wait, serials start at 1. `_v036` bodies of SemRoutable and RoutableCheck untouched.
- Build `ts3fixes.package.semroutable-save-1226-ea169` registered (lineage safespot-savefail, no repin). Agent source unchanged since `ts3agent.package.safespot-savefail-1226-ea169`: no new agent build.
- `ssremap --old` v0.3.5 (EA and Steam packages), `--tag v035`: 47 kept bodies match and are unique.
- **Not a blocker for v0.3.7, not from this branch** (harmless duplicate: the stack swap handles it, SavedStacks.cs:72-75, SsRemapCore.cs:30, so a v0.3.6 frame resumes correctly; `bugfix/strayhook-remap-1226` removes it later): `ssremap --old` v0.3.6, `--tag v036`: 1 of 9 kept bodies fails: `ScGateHook::StrayHook_v036` has the same checksum as the current `StrayHook` (SsRemap refuses it). `StrayCap.cs` is unchanged here; the body came in with #1619 on master (77e71adf0). Likely the checksum ignores the call token (`SepPick` vs `StrayOrig`) [inferred].
