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

- Agent 3: urnstone release built (§58.9, `CloudedIdentityUrn.cs`, selftest 16/16 mutations); re-cloud urn pin lifted under
  `kCloudedStableIds`; mark pin kept on purpose (born cemetery has no live descriptions; decision for Rodney). Stopped at the
  context limit before the native work.

## Next (in order)
1. Reserve hook (§58.8): native set of born + paged ids + call rewrites at `0x93968B` / `0x9396D7` via `PatchCalls`
   (clouded.cpp, Steam only), new `[Clouded] ReserveIds=0`; check `0x7CFC00`'s calling convention first (`hook-sites.ts --check`).
   Native selftest for the set + redraw loop with a mutation.
2. Remap native half: on `ReserveId` failure inside the page-in stream create, retry with a fresh id, report old/new to managed;
   managed pairs with `Collisions`, rewrites with `Remap`, logs `RemapLine`; an uncatalogued holder pins the lot.
3. Build `native.clouded-ids-1205` + `ts3fixes.clouded-ids-1205` (`--on kCloudedBorn,kCloudedVacant,kCloudedVenues,
   kCloudedOwnables,kCloudedStableIds` + `cloudedrecloud`, `unloaddesim`/`kCloudedDesimStub` per the recloud queues); native only
   when `track.ts status` shows no job (poll up to 30 min). Register both. (ts3fixes compiles clean at agent 3's commit.)
4. Queue `clouded-ids-1205.json` (SV + BP; copy `recloud-rc1k-1204` steps `recloud:<id>` / `recloud-in:<id>`): rabbit hole,
   NPC home with car, venue + a cemetery lot (urns with NPC dead Sims); ids equal at each step; `idsrefs` zero; the dead Sim's
   relationships + family tree equal before/after (needs a harness op: relationship count + genealogy parent/child ids per held
   description), ghost alarm back (`urns out/in` equal, `dangling 0`); logForbid `clouded-ids: differs`, `clouded-ids: dangling`,
   `unpaired=[1-9]`, `identity: collision`. Dry-run.
5. Statics release walk (§58.6 gap) or list them fail-closed; houseboat ext word through re-cloud (`row.ext = 0` at page-out,
   §58.6) or refuse a houseboat unit lot with a logged reason.
6. selftest-all: `swap-stack-audit` fixed by agent 3 (CloudedReplay.cs uses `Fixes.Bind`, table recomputed); integration must keep both
   (`rewind-smoke`, `offload3-closure`, `pr-preflight` time out under load, pass alone).
7. Fold at merge: rh-live hold / reader proxies into `CiLiveCustom`; cross-link rh-live's §56.
