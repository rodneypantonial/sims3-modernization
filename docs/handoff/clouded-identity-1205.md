# Handoff: clouded stable ids + central reattach list (2026-12-05)

Branch `gaps/clouded-identity-1205`, worktree `.claude/worktrees/clouded-identity-1205`. Design and status: docs/370 §58
(renumbered from §56; §56/§57 belong to gaps/rh-live-1205). Two agents so far; the second stopped at the context limit.

## Done
- Agent 1: `CloudedIdentityCore.cs` + `CloudedIdentity.cs`, switch `kCloudedStableIds` (off), hooks in CloudedBorn /
  CloudedHouseboats, selftest `cloudedidentity`.
- Agent 2: merged `gaps/f2-recloud-desim-1205` (commit b076ebf3a; row layout fix §58.6: `CL_PAGED` bit 23, `CL_SAME` in
  defer, paged rows 7 columns; native + managed selftests updated, census/recloud/unloaddesim/identity selftests pass).
  `CiOutGate` (CloudedIdentity.cs) wired into `RcOut` before `OutBegin`; reattach on every untouched failure. Collision
  remap core (`Collisions`, `Remap`, `RemapLine`) + 3 mutations (11/11 killed). Static results in §58.7 (urn) and §58.8
  (allocator), docs/51 V-660-58c, I-660-58d/e.

## Next (in order)
1. Urnstone release (§58.7 has every site): catalogue rows + descriptor in CloudedIdentity.cs: detach by assigning
   `Urnstone.DeadSimsDescription` = null (reflection field write, not `SetDeadSimDescription`), hold it keyed by urn id,
   refuse if `MyGhost != null` or the urn is in a Sim / mausoleum inventory; page-in: reassign, `CreateAlarmSpawnGhost`,
   `UpdateMaterialState`, `Fixup`. Id stubs for `BuffInstanceHaunted.mUrnStone`, `GrimReaperSituation.mGrave` /
   `LastGraveCreated`, `ScienceLab.mUrn`. Serve `SimDescription.Find` / `GetSimDescriptionsInWorld` misses for held
   descriptions (or refuse urn page-out until that exists). Then lift the urn pin (`RcObjectsRefusal` "pinned: urnstone" and
   the mark pin) only under `kCloudedStableIds`. The urn reader list from the RE pass was in a scratchpad file; re-derive if
   needed (79 sites).
2. Reserve hook (§58.8): native set of born + paged ids (filled from the born list rows' lots at page-out / mark: needs an
   icall to push ids, or native reads the lot vector at OutBegin) + call rewrites at `0x93968B` / `0x9396D7` via
   `PatchCalls` (clouded.cpp, Steam only), under a new `[Clouded] ReserveIds=0` key; check `0x7CFC00`'s calling convention
   first (`hook-sites.ts --check`). Native selftest for the set + redraw loop with a mutation.
3. Remap native half: on `ReserveId` failure inside the page-in stream create, retry with a fresh id and report old/new to
   managed; managed pairs with `Collisions`, rewrites refs with `Remap`, logs `RemapLine`; an uncatalogued holder pins the lot.
4. Build `native.clouded-ids-1205` + `ts3fixes.clouded-ids-1205` (`--on kCloudedBorn,kCloudedVacant,kCloudedVenues,
   kCloudedOwnables,kCloudedStableIds` + `cloudedrecloud`, `unloaddesim`/`kCloudedDesimStub` per the recloud queues),
   native build only when `track.ts status` shows no job. Register both.
5. Queue `clouded-ids-1205.json` (SV + BP; copy `recloud-rc1k-1204` steps for page-out `recloud:<id>` / `recloud-in:<id>`):
   rabbit hole, NPC home with car, venue + cemetery lot; ids equal at each step; `idsrefs` zero; logForbid `clouded-ids:
   differs`, `clouded-ids: dangling`, `unpaired=[1-9]`, `identity: collision`. Dry-run.
6. selftest-all: see the last run in the commit body; `swap-stack-audit` (CloudedReplay.cs CreateDelegate, from the base) and
   `rewind-smoke` (load flake) were the known non-lane FAILs.
7. Fold at merge: rh-live hold / reader proxies into `CiLiveCustom`; cross-link rh-live's §56.
