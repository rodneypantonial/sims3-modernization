# Handoff: gap E, CloudedHooks classifier (2026-12-05)

Branch `gaps/e-classifier-1205` (worktree `.claude/worktrees/gaps-e-1205`), from `gaps/bc-1205` + gaps A, A2, D merged (gap D's
offline-scan section renumbered docs/370 §40). Details: docs/370 §41, docs/51 V-660-19..21, I-660-28.

Done:
- `CloudedCore.ClassifyHooks` + `CloudedCensus.CldHooksOf/CldHookPin`: the cloudedborn mark pins by hook; class lists log
  `cloudedhooks: disagree`. Page-in kinds (REC/ENG/ENSURE) by hook. `CountNow`: kept spawns counted off-query (gapbc SV 27/26).
- Selftest `tools/selftest/cloudedcensus/run.ts`: fixture types per hook, CC fail-closed, DropByRecord, CountNow, 6 mutations.
- Build `ts3fixes.clouded-gape-1205` (staged `game-copy/ts3fixes.package.clouded-gape-1205`), queue `clouded-all-gape-1205`
  (dry-run clean, not armed).

Left:
1. Native pairing method (b), chosen (exact by construction, vanilla ids): in ts3native `[Clouded] Born`, gate the rel32 calls at
   `0xACE1F5`, `0x8351AA` (`0xB22B00`), `0xB6E4F2`, `0xB6E518`, `0xB6E52E` (`0xB6D8F0`), `0xB587D4`, `0xB587F9`, `0xB58826`
   (`0xB57F20`). Thunk: lot = `mgr+0x18` (stairs) or `mgr+0` (pool, platform); id = `lot+0x48/+0x4C`; skip (`ret 4`; `ret 8` for
   `0xB57F20`) when the id is in `g_clSet` and `g_clReq != id`, else tail-`jmp` (keeps RouteSnap's `0xB57F20` detour). After the
   page-in layer load (inside lot CS `+0xD0`, after scene add) call `0xB22B00(0)`, `0xB6E4F0`, `0xB587D0` on `lot+0x2B4/+0x2BC/+0x2C0`
   when non-null. None of these sites is in docs/68. Then remove `sCbArch` / `CbDropArchTwins` / WBD re-key and the Mark op 5
   pre-count of Stairs/Pool/Platform; check a save on a born lot before page-in. Not checked: callers of `0x835110`.
2. Review the first gape run's `cloudedhooks: disagree` lines (new pins listed in §41.2); then forbid `disagree` in the queue.
3. Gap D scan: label OBJK stubs with no script class as `(noscript) <OBJD name>` instead of `?product` (27 of 28 keys); the
   AppaloosaPlains key (in no installed package) stays pinned offline.
5. BP lot 0xF590003344965830 count-only 120/119 (§41.6): check in the gape run.
4. docs/51 has duplicate ids from parallel branches (I-660-17/18/19/20, V-660-13 twice): renumber at merge.
