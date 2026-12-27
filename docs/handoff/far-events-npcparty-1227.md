# Far events F3 (NPC party) handoff 12-27

Branch `feature/far-events-npcparty-1227` from 0ac4c0430597. Nothing committed or pushed (context cap hook). Does NOT compile.

## Done
- Adapter in `mods/ts3fixes/src/FarEventNpcParty.cs`: hook on `DisplayInvitation.Init` calls `FevAdd`; `Hold` writes nothing;
  a viewed, started party calls EA's `BringNpcGuests`; `End` calls `Exit`; 3 `// mutant:` lines; counters 9503-9508.

## Next
1. Fix CS0246 `Function` / `OneShotFunction` (lines 162-163): find their namespaces, add the `using`s.
2. Compile: `TS3_REF_DIR=<main checkout>/game-copy/assemblies node tools/setup/build-fixes.ts`; commit.
3. `tools/selftest/farevents/run.ts`, refs-resolve, docs-code, live-map.
4. Repro and queue (unseen against live, plus one midway view), dry-run only.
5. Last commit: repros.json, builds.json, selftest-all.ts, docs index.

## Core changes needed
- A lot already loaded at party start gets no view callback: the camera sees only the host.
- `FevFinishShown` sets `Viewed` on forced loads (save, travel) too.
- `Resume` runs after the reveal, so guests are placed a frame late.

## Unproven
Everything in game; `BringNpcGuests` called from `PartyStartingSoon`.

Stray build log `C:/ts3wt/f3-build.log` may be deleted.
