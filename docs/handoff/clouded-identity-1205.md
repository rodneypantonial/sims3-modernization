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

- Agent 4: build `ts3fixes.clouded-ids-1205` registered (read-back x7); harness ops `deadrel[:<id>]` + `recloud-kind:<kind>`;
  repros `clouded-ids-sv` / `clouded-ids-bp` + queue `clouded-ids-1205.json` (NOT ARMED); native reserve + page-in remap in
  clouded.cpp behind `[Clouded] ReserveIds=0` + native selftest (2 mutations killed). `native.clouded-ids-1205` built in a job gap
  (sha256 c8a12cc5cb98, commit ec9c3e117, full native selftest ok) and registered; managed rebuilt at ec9c3e117 (sha256 5c93b62c77de).
  Queue dry-run clean. Details docs/370 §58.10.

## Next (in order)
1. **Ghost rule (Rodney 11:10 + follow-up, FIRST)**: replace the urn refusal "its ghost is out" (`UrnDecide` ghostOut,
   `CiUrnsOf`): (a) household / playable ghost (`IsPlayableGhost`, player scope) still refuses; a ghost haunting a household Sim
   still refuses; (b) NPC ghost unseen (camera check, also on the household home lot): cancel all its interactions through EA's
   cancel path (haunt, scare, float, possess), then end it the way EA's `Urnstone.ReturnToGrave` does: `RemoveFromWorld`,
   `GhostCleanup(ghost, modifyHousehold: true)`, `CreateAlarmRequiredIdle` (24 h, then the daily spawn alarm at the urn; never
   restore the old position), through the shared `UnloadDesim` module; keep the description (urn hold); (c) seen: wait per frame
   until unseen, ceiling log line, then (b); (d) then the page-out proceeds. Selftest + mutations: only when unseen, actions cancelled
   first, description not disposed (the old mutation 'urn ghost out released' changes with it). Queue step: a night with the ghost
   out at the cemetery and the camera away -> de-instantiated -> urn clouds -> page-in -> the ghost spawns again at the urn on a
   later night (>= 24 h, V-660-58g). Facts: docs/370 §58.10 last bullet (all [V]).
2. Native + managed builds are registered (`*.clouded-ids-1205`); rebuild + re-register both after 1 and 3 (new names, repin
   the queue). Add `"Clouded.ReserveIds": 1` to the queue ini only after 3.
3. **Managed wiring of the reserve/remap**: `CloudedNative.Reserve(int op, uint lo, uint hi)` icall decl; op 1 for each id of a
   page set after `OutWrite` ok and for mark ids of still-born lots; op 2 at page-in; at `CiPageIn` read pairs (op 5, 6..9), feed
   `CloudedIdentityCore.Remap`, log `identity: collision remap`, op 10; op 0 at world load / quit. Rebuild + re-register both.
4. Statics release walk or fail-closed list; houseboat ext word through re-cloud (or refuse a unit lot with a log line).
5. selftest-all notes: `rewind-smoke`, `offload3-closure`, `pr-preflight` time out under load, pass alone.
6. Fold at merge: rh-live hold / reader proxies into `CiLiveCustom`; cross-link rh-live's §56.
