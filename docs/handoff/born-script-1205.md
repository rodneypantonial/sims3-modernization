# Handoff: born lots, stranded script state of every object (2026-12-05)

Branch `gaps/born-script-1205` (worktree `.claude/worktrees/born-script-1205`, base `gaps/born-urn-1205` e034317aa).
Read docs/370 §64 first.

## Done (static + offline, no game run, no game code)
- World-file script graph decoded for all 14 installed worlds: the group-attached list (V-660-60c's path) holds no lot object and
  no urn (V-660-64a). Lot objects bind by stream index through `BindLoadedObject` (V-660-64b).
- `tools/clouded-world-scan.ts --script-halves` (+ self-check with a mutation-tested owner rule): standalone records per class vs
  instances on lots the mark would let be born. Upper bounds: SS 29, SU 6, SV 4, other worlds 0 (+ MF 5 urns).
- Fixed the scan's `extraPins` that a holders merge lost (the tool threw on every run with the hook tables).

## Not built (blocked on the design change, decision for Rodney in §64.4)
- `kCloudedBornScriptState` / `CloudedBornScript.cs`, the build `ts3fixes.clouded-bornscript-1205`, the queue
  `clouded-bornscript-1205.json`, the census script-state hash.

## Next
1. RUN FIRST (existing queue, no change): `clouded-bornurn-1205.json` game 2 world-load line; expect `bornurn: world load stranded 0`
   (confirms I-660-64a). If it shows the 5 urns, §64.1's decode is wrong and §60.6 stands.
2. On Rodney's pick:
   (a) urn walk via the global `AlarmManager` (callback target an `Urnstone` with `Proxy == null`) in `CloudedBornUrn.cs`, plus a
       mark pin for lots holding a §64.3 standalone class; or
   (b) native: record the script index of each born-skipped lot record, read `mObjectGroupReader[index]` before `EndLoadObjects`,
       park by object id, transplant at page-in.
3. Census: per-object script-state hash in the round-trip census (persisted instance fields, order-free).

## Rules kept
No game runs, no counters reserved, native unchanged.
