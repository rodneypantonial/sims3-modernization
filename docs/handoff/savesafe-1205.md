# Handoff: clouded save safety (gaps/savesafe-1205, 2026-12-05)

State: docs/370 §53 matrix written; S2 (manifest prune) and S8 (food-truck destination page-in) fixed and built; queue
`clouded-savesafe-1205` written and dry-run, NOT ARMED. Stopped at the context limit.

Next, in order:
1. **S4 writer RE** (Opus, static): read EA's save writer `0xC6F520` and the per-lot object-layer write; confirm "live objects
   only" (§51 skim, inferred). If a lot's layer is one resource per lot keyed by lot id, design: in `SaveGameHook` after EA's
   write, put the world file's object-layer resource for each fully-out lot (manifest row, not foreign) into the save package;
   lots with foreign objects (ponds, spawns) page in before the save instead. Must stay byte-exact with what a vanilla first
   visit would save, or the mod-off load is not vanilla. Rows go to docs/51.
2. **S3 save mid page-in**: a pre-save step on `OptionsModel.SaveGame` / `SaveGameSynchronous` / travel saves (hook pattern:
   `DisposeSaveHook`, `CtKeepSaveHook`; today only installed under their own switches) that finishes `CbRunChecks` for lots
   with pending checks, or native manifest rows flagged pending that the reload clears and pages in again. A harness op that
   pages one lot in and saves in the same pass is needed to prove it.
3. **Harness mod-off load**: two jobs sharing a save (job 1 clouded save, job 2 release asi without `[Clouded]` loads it and
   counts objects on the manifest's lots, job 3 clouded again loads job 2's save: nearest-earlier manifest refills).
4. Re-cloud lane: extend "never prune" to page files (`ClPrunePages`), §38 R5.

Offline count of lots freed: unchanged from §50 (368 born with all levers); this lane frees no extra lots (no keep).
