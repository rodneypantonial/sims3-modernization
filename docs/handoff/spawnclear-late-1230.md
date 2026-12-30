# spawnclear-late-1230: a refused re-cloud destroyed objects (2026-12-30, built, NOT RUN)

Fault [verified in code]: `CloudedRecloud.cs` ran `SgClear` before the page write and before the later refusal points
(pageset, sliced walks, census / stale / NPC checks, festival, owner, task, rabbit hole, ids release, alarm running,
keep register, native begin, seed, keep arm, write). The log of 2026-12-30 shows 3 meteor rocks cleared, then a refusal.

Design: the re-cloud calls no clear. The page holds every object. At the commit (row written) the lot goes on `sSgDue`;
`SgPagedIn` runs `SgClear` for it after the page-in check. Same object list, same household exemptions. No new switch.

Alternatives not taken: clear just before the write (the write can still fail); clear after the write with the objects
left out of the page (native omit needs a keep row and a native change, and the spawner sets would point at missing records).

## Static review
- No clear, no yield and no refusal between a destroy and the commit: there is no destroy before the commit.
- The census, pose and refs are no longer retaken; they are taken with the spawns present, and the page holds them.
- A keep op no longer re-reads its drop list: nothing was destroyed.

## Pre-mortem
- Session-only list: after a quit, or a save that carries the page content without a page-in, the objects stay (kept, never lost).
- The page set and the refusal walks now see gated spawns: a lot may be refused where it clouded before [not verified].
- A spawner off the lot loses the set entry when the drop destroys its spawn; after the page-in it may spawn one extra before the clear [inferred].
- The page-in that ends a session save clears too, as the old order did.

## Other early side effects
- OPEN, same class, `CloudedBorn.cs:782` (born mark at a new game's first load, not a re-cloud): `SgClear` runs before
  `CbShellExt` can keep the lot, before `HbMarkUnits` can find a unit not whole, and before `Mark` can refuse. Not changed:
  the row's census is taken after the clear, so moving it needs a dry count or a second mark.

## v0.3.7
Not affected [verified at tag 790682275a]: no `SgClear`, `CloudedSpawnGate.cs` or `CloudedRecloud.cs` in the tree.

## Left to do
EA and Steam ts3fixes builds + `tools/builds.ts add ... --commit`, fix-ledger row, PLAN.md line, index line, queue.
Queue: copy of `stereo-keep-savematrix-rerun3-1230-ea.json` (worktree matrix-lot-compare-1230) on lot 0xF5900033F11ED680:
one attempt refused after `recloud begun` (no `spawngate cleared` line, objects on the lot unchanged), then one that succeeds
and is paged in (`spawngate cleared ... via=recloud` after the page-in).
