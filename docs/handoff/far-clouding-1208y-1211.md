# Handoff: far-clouding-1208y-1211 (2026-12-11, stopped at the context cap)

Branch `feature/far-clouding-1208y-1211`, worktree `.claude/worktrees/far-clouding-1208y-1211`, base dev tip 4b24d6d83
(merge/clouded-cost-1208x3). Brief: docs/410 §4.2, §4.3, §6 S1/S2, §7 (dev `docs/far-clouding-merge-1210` @2109d329a).

## Done (committed, NOT built, NOT selftest-all run)
- Merged bugfix/careers-settle-1208x-1211 9b478d26e (builds.json conflict: both sides kept; comma fix commit after it).
- Reserved: fixes 6247-6248 (`fixes-6247`), docs/51 §803 (`ledger-803`, not written yet).
- S1 gate truth (FarTake.cs): `UhOn()` = `UhGate() == 0`; inputs in order unloaddesimfar, unloaddesim, cloudedborn, farsimt3,
  farsimshadow off, farsimt4, farhold, **farsimoneinst (FS-5)**, **farsimnraas (FS-14, only while NRaas SP is loaded: `FsnSp() < 0`)**,
  [Far] Surface, far driver, stood down. Counter 6247 = first missing index; log line `clouded-desim: far gate open|closed (first
  missing X)` on change, 20 a world, reset in UhReset; farstate line adds `gate= save-keep= kept=` (old `far state on=True ` regex
  still matches).
- S2 save keep: new switch `kUnloadDesimFarSave` / `unloaddesimfarsave`, default ON (clouding all-on rule; acts only with the gate
  open, so inert in the RC set). `FarSimT4Core.Flush(ops, save, keep)` skips ids in keep (`Kept`); `Ft4Flush(save, savePath)` passes
  `sUhNoPh` on the save hook and on FpUnparkAll(true) (save + travel); frame switch-off still rebuilds all. Kept takes stay held after
  the save, so sFt4Desc (far career / far-rh-l1) keeps them. Counter 6248 = kept total; log `farsimt4: N clouding take(s) kept held
  through the save|travel flush`. Tuning xml line in build-fixes.ts, Fixes.cs case + counter comment.
- Selftests: farsimt4 (keep cases; manual mutant killed), unloaddesim (gate order/names/read-back/save-keep shape; 2 manual mutants
  killed). Both pass.
- repros.json: clouded-desimfar-bp, clouded-tpgate-far-bp, farcareer-bp, farrhl1-sv/-holiday-sv/-freewill-sv patch steps now also set
  farsimoneinst + farsimnraas true (else the new gate closes and far-rh-l1 loses its takes).

## Left
1. Fixes.cs counter-name list / registry.md row 6247-6248 text (reserved row exists); docs/410 status lines; docs/51 §803
   ([inferred]: Q1 clouded-home residents made at page-in; travel keep is consistent with today's no-T3-park travel path).
2. PLAN.md line; docs/index.md line for 410 if missing on this branch.
3. Build: `node tools/setup/build-fixes.ts` (ts3fixes) + agent unchanged; native unchanged (asi/ini = 1208x3 pins). Register
   `ts3fixes.package.far-clouding-1208y-1211` (+ a `-desimfar` variant if the far queues need the far switches baked in, as 1208o did).
4. Queues (copy from clouded-desimfar-1207-cost1208 / far-rh-l1-1210-1208x3 / clouded-saveload-source-1209-1208x, repin to the new
   package; ini `Far.Surface: 1` for far jobs): correctness (desimfar BP, tpgate-far BP, far-rh-l1 SV) with logRequire
   `clouded-desim: far gate open` + `kUnloadDesimFarSave` read-back + regexCases; **save matrix** queue: save/load roundtrip after a
   far take (kept line, no page-in during save, `desim: reinstate` at load), quit-save, travel save (FslTravel), old-save load
   (pre-1208y save), household untouched (logForbid `clouded-desim: household-touched`, `farsimt4: .*must be 0`). Use
   tools/harness/save-matrix.ts cases where they fit. Dry-run all (reachability check).
5. Chain `probe-out/queue/backlog/25-clouded-1208y.sh` modelled on 20-clouded-1208x3.sh: wait for ` chain clouded-1208x3 END`.
6. `node tools/selftest-all.ts --changed`, then one full locked run (no tail pipe); commit; push to dev.

Caution: msys `sed -i` drops CR in CRLF files (Fixes.cs, repros.json are CRLF); fixed once with a node rewrite. Use Edit / node.
