# Handoff 1224: save-trip-hold (review findings, context cap)

Branch `bugfix/save-trip-hold-1222`, worktree `.claude/worktrees/save-audit-1222`. Code commit 8fd0a575b5. Managed compiles
(`node tools/setup/build-fixes.ts`, exit 0). No push, no merge, no game run.

## Decision (Rodney 2026-12-24)
Asked whether a trip may destroy the urn of someone who died in the player's own household when it cannot be repaired:
"Leave the urn broken". That urn is never destroyed, stays broken, the trip goes ahead. NPC urns keep the 2026-12-23 rule
(repair, else destroy the urn object after the full copy). **Still to be written into docs/370 §241.**

## Done in code (no selftest yet)
- Own urn test (`BuOwnUrn`, CloudedBornUrn.cs): `mOriginalHouseholdId` (EA saves it on the urn at death) = active, travel or any
  ever-played household (PlayedHouseholds.cs), or `PlayerMoveable`. Unclear = own: no id, NPC household, no active household,
  played list not read. Living or playable ghost keeps the old rule (holds the trip).
- Finding 1: copy op 19 (18 = "carry broke" on the fold), CL_IC_VERSION 21 (20 = feature/recskip-player-path-1224); nothing is
  marked or destroyed below 21.
- Finding 2: destroy moved into the write delegate after CslSaveRefuse/SgRefuse/BuSaveRefuse (`BuDestroyAtWrite`), never on the
  copy-only path.
- Finding 4: HomeHook gives the visa days back on a throw.
- Finding 6: switch `kCloudedUrnTripDestroy` (ON).
- Trip check log is now `... not attached L to destroy D kept K`.

## Left
1. `tools/selftest/saveaudit/run.ts`: add `BuDestroyArmed`, `BuStaysBroken`, `BuOwnUrn`, `BuOwnId`, `BuDestroyAtWrite` to the
   extracted methods and stubs (`sPlayed`, `sPlayedStoreReady`, `PlayerMoveable`, `mOriginalHouseholdId`, `kCloudedUrnTripDestroy`,
   `CloudedIc.Version`). Cases + mutants: household urn kept and trip goes; unclear owner kept; NPC urn destroyed after a copy;
   copy failed = nothing; old native = nothing; refusal after the mark = nothing. The wiring check for the call site moved.
2. `clouded-test.h` ~1203: the read-back block calls op 18, change to 19. Then `native/ts3native/build.cmd <out>`, bump the
   version string in ts3native.cpp, register native + ts3fixes (tools/builds.ts, lineage save-audit-1222), repoint the queue.
3. Queue regexes (:65, :107 `not attached N$`) to `not attached N to destroy \d+ kept \d+$`; `hhurn*` ops are off under
   `releaseDefaults` (set kCloudedUrnTestOps in the queue or build); repros.json ~396025 sits after the sweep block.
4. householdexempt sites.json:595 pins a removed line; docs/handoff/travel-save-hold-1213.md:88,103 stale.
5. docs/370 §241 (decision + the above), ledger, docs/51, PLAN.md.
6. Minor findings (repeated refusal, try/finally, fare window): not looked at.

## Finding 3 (established from decompiled code, not run) and questions for Rodney
- The urn object leaves the travel save. `Genealogy.mSim` is a persisted field, so a dead Sim with living relatives (or a
  Relationship) stays reachable [inferred]; one with neither has no holder left and probably leaves the save. Q: may that record go?
- The full copy is of the last save on disk: a Sim that died after it is not in the copy. Q: still destroy then?
- A household urn that stays parked is not in the travel save either (only in the full copy), same as the trip-home last round.
  Q: is that what "stays broken" may mean?
- Urns with no recorded household are all kept, also NPC ones.

## Expected conflicts with the fold (710c00c560)
clouded-carry.inl (ops 18/19 and the mutant comments), clouded.cpp:130 (IC version, 20 from recskip), clouded-test.h op block,
CloudedSaveBarrier.cs (RedoWrite / write delegate), CloudedCarryCore.cs, Instantiator.cs + build-fixes.ts tunables,
docs/registry.md, PLAN.md, builds.json.

No runs left alive.
