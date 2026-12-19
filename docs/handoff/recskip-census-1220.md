# recskip-census-1220 fix lane: handoff (context cap, 2026-12-20 night)

Source triage: C:\ts3wt\_selftest-logs\recskip-census-1220.md. Branch bugfix/recskip-census-1220 from dev bugfix/gapa2-protest-lights4-1220 (ceb755bc1),
worktree C:\ts3wt\recskip-census-1220 (game-copy junction made). Nothing built, queued, pushed or chained yet.

## Done (WIP commit, does NOT compile yet)
- mods/ts3fixes/src/CloudedRecSkip.cs
  - RsObjOk also refuses a record with slotted children (new RsHasKids): pick-side fix, the parent of candles / auto-plant fruit is never skipped.
  - RsPageInAll no longer censuses in the same call (objects join the lot list a tick later); returns the pagein summary line.
- Compile error: `GameObject` has no `Children` (csc CS1061, EA 1.69 refs). Children API to use [inferred from metadata strings only]:
  Sims3GameplaySystems has `GetChildren`, `GetChildrenAsList`, `GetSlottedObjects`, `get_Children`; SimIFace/ScriptCore have `GetChildren`.
  Check the real member (ildasm on game-copy/assemblies-ea169/Sims3GameplaySystems.dll, look for GameObject/IGameObject Children /
  GetChildren / GetSlottedObjects) and fix RsHasKids. Keep `catch -> true` (unknown = not skipped).
- Build note: build-fixes.ts needs an ABSOLUTE TS3_BUILD_DIR (relative build/ea169 fails: csc runs in src/, ref/Sims3GameplaySystems.dll not found):
  `TS3_REF_DIR=C:/ts3wt/recskip-census-1220/game-copy/assemblies-ea169 TS3_BUILD_DIR=C:/ts3wt/recskip-census-1220/build/ea169 node tools/setup/build-fixes.ts`

## Left
1. Fix RsHasKids, build EA package, copy to game-copy/ts3fixes.package.recskip-census-1220-ea169, builds.ts add (kind.lane-mmdd), refs-resolve-check.
   Native side unchanged (pick-side fix only), so asi/ini stay rc1219d-fold-1219-ea169.
2. Repro clouded-recskip-sv (tools/harness/repros.json): after the `pagein` step and after the `pageout` step add `waitS: 5` and a separate
   `reflect_call CloudedRecSkip census` step (census line count stays 4: load, after pagein, inline in pageout after the destroy, after pageout's pagein).
3. Queue tools/harness/queues/clouding-recskip-fix-1220.json: copy job gapb2-recordskip-r2 from C:\ts3wt\gapb2-recskip-homesat-1219
   tools/harness/queues/clouding-gap-b2-rerun2-1219.json (header + regexCases too), id recskip-fix-r1, fixesPackage = new package,
   gateBranch = bugfix/recskip-census-1220; add logForbid `clouded: create-fail lot=` : 0 (+ regexCases) and keep
   `recskip: census lots=3 equal=3 differs=0` : 4 and the per-lot differs forbid. Dry run exit 0.
4. Selftest case for the attached-object rule: no managed recskip unit exists; if added, make it a pure predicate (hasKids -> not a candidate).
5. fix-ledger entry, docs/370 §57 note (pick never skips a parent; census after a page-in is a later call), PLAN.md line; selftest-all; gate-check;
   push; chain `TS3_PROPAGATE=0 node tools/harness/chain.ts start recskip-fix-1220 --after <tail> <queue>`; autoshare from
   C:/ts3wt/_selftest-logs/chain-autoshare-gap2rerun3.ts (unique folder); line in C:\ts3wt\_selftest-logs\rc4-ea-handoff.md; PR #3 note.
- Skipped on purpose: save reload census check (handoff item 4 of the triage) needs native out-list semantics after load_save; not in this lane.
