# clouding-merge-1228 handoff (2026-12-28)

Worktree C:\ts3wt\clouding-merge-1228, branch merge/clouding-release-1228, base fcc0bc3a8 (step 4).
game-copy is a junction: remove only with tools/worktree-clean.ts. Not pushed. No builds, registrations, pins, game run, gate or full selftest.

## Done
1. 6b2fe43b9 Save As keeps the old save (c6cb63bdf). Clean merge. saveguard, savebarrier, saveaudit, compaction: exit 0.
2. 69efa2210 A, no lot saved empty (289364a25). Conflict: docs/index.md only (both lines kept; a leftover diff3 marker
   is removed in the handoff commit). saveguard, savebarrier, savecomplete, rhcloud, recloud: exit 0.
- Save As and A share CloudedSaveBarrier.cs, clouded-test.h and saveguard/run.ts: hunks are disjoint, no function changed by both.
- Selftests must run with the worktree as cwd (`env -C <wt> node tools/selftest/<x>/run.ts`); savebarrier reads cwd.

## Left, in this order
3. B, move-in and family switch: 7e84f4c08 (C:\ts3wt\movein-switch-go-1228, base ebdecdca7).
4. C, short trip wait: a6983bcaf (C:\ts3wt\trip-short-wait-1228, docs/1073; review PASS, findings fixed). Touches
   CloudedCore.cs, CloudedTravelHold.cs, saveaudit/savecomplete/directsave tests, shared with Save As and A: keep the stricter rule.
5. v0.3.7 master 332866d2c8 (already fetched from dev, fetch only). FvcRoad: if a lane carries port d7e43c7a6, keep master's
   version, do not double it. Base with step 4: 955fc05bd.
SwRenew later.

## To settle in step 3 (read "For the merger" in docs/handoff/movein-switch-go-1228.md)
- Expected conflicts: CloudedSaveGuard.cs, savewrite.cpp, ts3native.cpp.
- SgMarkBad (CloudedSaveGuard.cs:271, step 4 has lot-source-keep ops 20/21/22): add SgMarkBad(id, true) in CmiLetGo and
  FsNote (switch "Yes"); check nothing clears the mark while the lot is out (:755 SgMarkBad(.., false) path).
- Doubled placeholder: SgLastTry (CloudedSaveGuard.cs ~707, "a doubled spawn is better than no save") with
  CloudedBorn.cs ~1343 `if (any) e.RemoveAll(g => CbInUse(g, anySim))`: not examined yet.
- Native op 20: bugfix/separate-save-load-1227 is NOT an ancestor and ClSourceAsk is not in the merged tree, so there is no
  clash here today. When that branch comes in, renumber its op (24, 25 taken; 26 is lot-repair-page-1228).
  The same applies to the `sep` predicate note in B's handoff.
- registry-reservations.json: the main checkout has uncommitted lines (docs/1072 and others): take only these lanes' lines.
- Native build + native selftest NOT run on any merged head (Save As handoff: its last native build failed on
  C_STEER/C_G12R/C_G0H means, load flake [inferred]; the changed op 25 assert is not shown to have run). Run build.cmd
  (CRLF copy) after step 3.
