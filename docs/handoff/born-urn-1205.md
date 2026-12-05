# Handoff: born cemeteries, option B (2026-12-05)

Branch `gaps/born-urn-1205` (worktree `.claude/worktrees/born-urn-1205`, base `gaps/clouded-identity-1205` ba5db2812).
Read docs/370 §60 first (static answers, gap table, plan), then §58.9 (`CloudedIdentityUrn.cs`, the code to extend).

## Done
- Static pass (§60.1-§60.3): description location, EA's load and bind path, gap table. Ledger V-660-60a/b, I-660-60a/b.
- Offline count: urn records per installed EA world (only Moonlight Falls: 5). Method: decompress resource `0x06B981ED` of each
  `.world` and count records by class with the parser of `tools/harness/save-sources.ts` (`readObjs`).

## Not done (in order)
1. Wait for Rodney's decision (§60.5): the gain is at most one MF lot.
2. If go: read `Simulator_AddObjectImpl` `0x76CC70` (closes I-660-60a: script-only urn under the guid, or failure + fresh id).
3. Build §60.4 in `CloudedBornUrn.cs` (own file) + `CloudedIdentityCore.BornUrnDecide` / duplicate check (selftest
   `cloudedidentity`, + mutation), switch `kCloudedBornUrns` (Instantiator + `tools/setup/build-fixes.ts` xml, default off).
   Hooks: `CloudedCore.UrnLift` at line `if (HasIface(ifaces, "IUrnstone"))`, `CldPinOf` urn line, ctx bit 8 in
   `CldHooksReset`, capture call in `CbWorldLoaded` after `CloudedNative.Open`, lot-0 list in `CiUrnsReattach`, clear in
   `CbWorldQuit`.
4. Per-lot mapping of MF's 5 urns: decode `ScriptObjectGroupData.mObjectGuids` (record 168 in MF's graph points at lists) and
   find the guids as the u64 record ids in the lot layers, or take it from the game-1 census.
5. Build `ts3fixes.clouded-bornurn-1205`, register; queue `clouded-bornurn-1205.json` (MF + SV control), dry-run.

## Rules kept
No commits on `gaps/clouded-identity-1205`; no game runs; no counters reserved.
