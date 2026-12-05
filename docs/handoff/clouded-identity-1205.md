# Handoff: clouded stable ids + central reattach list (2026-12-05)

Branch `gaps/clouded-identity-1205`, worktree `.claude/worktrees/clouded-identity-1205` (game-copy junction made), base
`gaps/clouded-integ-1205` e15d1db97. Design and status: docs/370 §56. Stopped at the agent context limit.

## Done
- `CloudedIdentityCore.cs` + `CloudedIdentity.cs`, switch `kCloudedStableIds` (default off); hooks in CloudedBorn (mark ids,
  page-in / round-trip check, ops `ids` / `idsrefs`) and CloudedHouseboats (unit mark). Selftest `cloudedidentity` (in selftest-all).
- ts3fixes builds compile (`--on kCloudedBorn,kCloudedVacant,kCloudedVenues,kCloudedOwnables,kCloudedStableIds --tag
  ts3fixes.clouded-ids-1205`). NOT registered (needs the code commit; do `node tools/builds.ts add build/ts3fixes-on-...package
  --name ts3fixes.clouded-ids-1205 --commit <sha>`; park as `game-copy/ts3fixes.package.clouded-ids-1205`).

## Next (in order)
1. Native: no registered native build of this base (§55 layout). `native/ts3native/build.cmd` runs the native selftest, so only
   when `node tools/harness/track.ts status` shows no job. Register `native.clouded-ids-1205`. (Or pin to the integ agent's
   `native.clouded-integ-1205` once it exists, if the native layout matches.)
2. Queue `tools/harness/queues/clouded-ids-1205.json` + repro (copy `clouded-born-sv` / bp): game 1 mark, game 2 born, `ids`
   after the first page-ins (`clouded-ids: first ... unpaired=0` per lot; remade only Mailbox/TrashCan-like classes), fill to 0,
   `ids`, save, reload, `idsrefs` must read `differs 0 pending 0 ... dangling 0 ... career-unresolved 0 vehicle-new 0`.
   Lots: one rabbit hole (needs kCloudedVenues), one NPC home with a car (kCloudedOwnables), one venue; `venuetype` op for venues.
   Page-out steps (`recloud:<id>` / `recloud-in:<id>`) only after the recloud merge (not in this base); then wire
   `CiRelease(lot, walkHits)` into recloud's Out before OutBegin with the Dangling walk's "Type.member" hits, `CiPageIn` runs
   from CbFinish already. logForbid: `clouded-ids: differs`, `clouded-ids: dangling`, `unpaired=[1-9]`. Dry-run.
3. Urnstones (Rodney ~10:15, added scope, NOT started): catalogue row `Urnstone.DeadSimsDescription` kind kRelease: at page-out
   detach the description from the urn without dispose, hold it keyed by the urn id, reattach at page-in. Static first (docs/370
   new §): what urn Destroy / Dispose does to the description (dispose, relationships, genealogy, ghost), readers of the urn
   object (night ghost spawn alarms, mourn / ghost interactions, mausoleum / cemetery inventories, memories / moodlets, family
   inventory urns never clouded), links that point at the urn object (store as id stubs). Saves: S4-A pages in before a save.
   Queue: add an urn lot (SV or BP cemetery): page out, page in, dead Sim's relationships + family tree equal, description not
   disposed, ghost works. Needs the recloud page-out.
4. Fold at merge: add rh-live hold / reader proxies to `CiLiveCustom`; renumber I-660-56a/b.
5. Doc number clash: `gaps/rh-live-1205` (8603f5c3b) also wrote a docs/370 §56 (ObjectGuid stable across clouded -> paged, same
   finding as §56.1 here, docs/51 V-613-1/3). Renumber this section at the merge and cross-link; do not re-derive.
6. selftest-all on this branch: 2 FAIL, neither from this change: `swap-stack-audit` (CloudedReplay.cs:358-359
   CreateDelegate, in the base) and `rewind-smoke` (toy timing under load while a game job ran; the flake fix 5d6c7a4c3 /
   35711136b is still to be cherry-picked into integ).
