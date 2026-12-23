# Handoff: do v0.3.5 / v0.3.6 saves load on the third fold? (2026-12-24)

Branch `feature/old-save-load-1224` (from `bugfix/third-fold-selftests-1224` f9f715be6d).
State: research done, **no queue written**, no dry run, no `test-audit.ts`, nothing run in game. Stopped at the context limit.

## Released files on disk (main checkout `game-copy/`) [verified by sha256]

| Release | asi | ini | ts3fixes.package |
|---|---|---|---|
| v0.3.5 Steam | `v035-public-release-1219/unz/ts3native.asi` (3343d54d) | same folder | `v035-public-release-1219/ts3fixes.package` (0140b3c5 = `v035-final4-1215-steam167`) |
| v0.3.5 EA | zip `ts3native-ea169-v0.3.5.zip`: asi 5308923c (= `earc-v035-1213b`), ini 59006bf5, package 78e88cc9 (= `v035-final4-1215-ea169`) | in zip | in zip |
| v0.3.6 EA | zip `v036-public-release-1221/ts3native-ea169-v0.3.6.zip` = `v036final3-1221-ea169` (asi 59f372ae, ini 7907fdb4, package 8b3f0908) | | |
| v0.3.6 Steam | `ts3native.{asi,ini}.v036final3-1221-steam167`, `ts3fixes.package.v036final3-1221-steam167` | | |

v0.3.6 Steam = published Steam files is [inferred] (only the EA zip is on disk).

## Proof that a job is not hollow (reuse, nothing to build) [verified in source]

- Job key `"agentArm": "sim_gone_load"` (`SimGoneLoad.cs`). On the load it reports `sim_gone_load_methods.droppedChecksums`
  (saved frame methods the new build refused, up to 64) and `sim_gone_load_saved_frames` (restored frames per Sim).
- Checksum = FNV-1 of the IL without tokens (`tools/il-checksum.ts`), so a released hook's checksum computed from the released
  DLL, present in `droppedChecksums`, proves the save held that frame and the new build dropped it. Works for v0.3.5 too
  (`savestackdump` is not in the v0.3.5 package; v0.3.6 has it and it names frames at save time).
- `tools/harness/sim-gone-diff.ts` parses the result line. Missing intersection = HOLLOW, never PASS.
- A released frame whose checksum equals another new method is remapped, not dropped (counter 760), and is not in that list:
  v0.3.6 `LsfGhostHook.GhostHook` into `BfxSingedHook.AddHook` (see hookframes-review-1224.md). No reliable way to catch it
  was found (a Sim asleep in `GhostToSim`); not covered.

## Cases

Do not rely on one chosen hook. Use an ordinary busy save: a household Sim at work in a rabbit hole, another walking or in a
two-person social (docs/1016 table: `LoopIdleHook`, `BuRouteHook`, `SfHook`, `SrSetupHook` often hold a sleeping Sim), then judge
"droppedChecksums holds at least one released hook checksum". Career hooks named in the first brief (WorklotHook, GradHook,
ReqHook, SetupHook) are clouding household hooks: whether the released defaults install them was not checked.

Checksums gone on the new side: 102 hook methods for v0.3.5, 77 for v0.3.6 [verified by script, against
`thirdfold1223s-steam167`, which is OLDER than f9f715be: rerun against the merger's build]. Not filtered by "can sleep"
(`tools/old-frames.ts` on `bugfix/old-frame-check-1224` does that).

```js
// node tools/extract-assemblies.ts <dir>/{head,v035s,v036s} <package>, then:
import { methodSums } from './tools/il-checksum.ts';
const d = n => methodSums(`<dir>/${n}/Ts3Fixes.dll`, 'Ts3Fixes');
const head = new Set(d('head').map(m => m.sum));
for (const r of ['v035s', 'v036s']) console.log(r, d(r).filter(m => !head.has(m.sum) && /Hook/.test(m.type)).map(m => m.type + '.' + m.method + ' ' + m.sum.toString(16)));
```

## Next

1. Queue, per release: make job (released asi + ini + package, `releaseDefaults`, steps of repro `save-stackmap-make-off`
   without its `savestackmap` steps, `save_game`), load job (new build placeholder, `agentArm: sim_gone_load`, `save_census`,
   run on, `sims_activity`, save again), reload job. Template: `queues/save-stackmap-1214-ea.json`, `scriptErrorsMax: 0`.
2. A small verdict (or `logRequire` on the result line) for the checksum intersection.
3. `test-audit.ts`, queue dry run. Estimate [inferred from the template's limits]: about 15 min per release, 30 min total.
