# Handoff: EP census fixes (2026-12-09)

Branch `bugfix/clouded-ep-census-1209` (worktree `../s3m-epcensus`, off `dev/merge/clouded-cost-1208` 99bfbf5cf). EA worktree
`../s3m-ea-epcensus` on `bugfix/ea-ep-census-1209` (off d410c8748) exists, nothing cherry-picked yet. Spec: docs/370 §162.

## Done (commit on the Steam branch)
- A Spirit, B tomb treasure (born-only guard = exactness fix + kept roll), C bound replay calls (all no-arg instance Invoke sites
  in the clouded replay shells), D social jigs. Steam ts3fixes builds (`TS3_REF_DIR=<main checkout>/game-copy/assemblies node
  tools/setup/build-fixes.ts`); CheckLiveMap regenerated (CbJigHook 1, CbSpiritHooks 2).
- Selftest `tools/selftest/epcensus/run.ts` (registered in selftest-all): 24/24 condition outcomes, 15/15 core, 10/10 shape mutants.

## Open, in order
1. **E SU science park** `0x29BC0050C0AD99A0`: EA's 0-minute alarm assembles a `MultiGameObjectBase` station; ids check reports
   `extra LeverOfDoom,MagneticPulseArray,MindMelderModule,PadTieNode unpaired=4`. Coordinator guard: count as remade only when
   ids differ but the part count, the station identity and the links equal the mark; prove the assembly cannot leave old parts
   plus new ones (duplicate parts mutant must fail). Read EA's MultiGameObjectBase assembly (decompiled Sims3GameplaySystems /
   StoreObjects) and the ids pairing in `CloudedIdentityCore.cs` (`clouded-ids: first ... remade= unpaired=`). Add the rule to
   `CloudedEpCensusCore.cs` + epcensus test/mutants.
2. Static checks left from the coordinator list: confirm `SocialJig.OnStartup` swap is accepted (no inline shape) and
   `SpiritMaker.MakeSpirit` 4-arg overload resolves (`ts3fixes.applied` lines at the first run; build passes).
3. EA: cherry-pick the Steam commits onto `bugfix/ea-ep-census-1209`, build EA ts3fixes (EA assemblies: game-copy/assemblies-ea169),
   register set `clouded-1208l-ea169-sp-fix2c` (fix2 + these) in builds.json with sha256 (`tools/builds.ts`).
4. Repin `../s3m-ea-eptri/tools/harness/queues/world-census-ep-1208l-sp-fix2-ea-rerun1-1209.json` as
   `world-census-ep-fix2c-rerun-1209-ea.json`; dry-run with `TS3_MACHINE=ea-laptop TS3_LAUNCH=ea`.
5. docs/51 entries: I-? "Jig.ExportContent false means the save writer skips jigs" (inferred from the false return; verify in the
   writer), "a Spirit made before the mark of a born lot is the native-only one seen at the page-in" (inferred).
6. Pre-mortem for the first rerun (close each): (a) hooks refused at Patch (applied log) -> origin never recorded -> A/D still
   differ: check `ts3fixes.applied`; (b) the 1st-session Spirit at the mark made before the hook ran (world-load spawn) -> counts at
   mark only; (c) Spirit/jig from the save in a reload session has no record -> still counts (by design, fail-closed); (d) roll
   objects inside a chest inventory have no LotCurrent -> not kept (then still extra: check the `made=` count on the replay line);
   (e) docs/370 §162 number may clash with bugfix/clouded-master-repush-1209 on merge (renumber via the merge flow);
   (f) existing gap, not fixed: a born lot paged in on a save reload (no TravelComplete this session) is never rolled, vanilla's
   save holds the arrival roll.
7. Readiness numbers for E, then the full report (branch coverage, mutants, dry-runs, closed pre-mortem) in §162.
