# Handoff: second born-mark pass (docs/370 §171), 2026-12-09

Stopped at the context limit. Code, tests and docs are committed on `feature/clouded-second-mark-1209` (worktree `../s3m-secondmark`,
game-copy junction inside: unlink it before any removal). Target fold: 1208q. No game runs were made.

## Done
- `mods/ts3fixes/src/CloudedSecondMark.cs` (new), hooks in `CloudedBorn.cs` (`Cb2Reset`, `Cb2Defer`, `Cb2Arm`, `Cb2Step`),
  core in `CloudedCore.cs` (`SecondHomeGate`, `SecondRowGate`, `SameRead`, `SecondPassDue`, `SecondPassLine`, reason `kChangedSinceMark` 27).
- Switch `kCloudedSecondMark` (Instantiator, default off) + `TUNING_XML` entry in `tools/setup/build-fixes.ts`.
- householdexempt: 23 cases, 60/60 mutants (9 new), 35 shapes, 3 new sites. `build-fixes.ts` compiles (Steam refs).
- docs/370 §171, docs/51 §741 (reserved via registry), PLAN entry.

## Left (in order)
1. Steam build: `node tools/setup/build-fixes.ts --tag clouded-second-mark-1209 --on <the 52 non-default keys of
   ts3fixes.package.clouded-travel-home-1209 (builds.json "tuning")>,kCloudedSecondMark`; register
   `ts3fixes.package.clouded-second-mark-1209` with sha256 / tuningDigest / srcDigest (pair: 1208o asi / ini / agent).
2. Steam queue `tools/harness/queues/clouded-second-mark-1209.json`: copy the SV census + sweep jobs of `clouded-travel-home-1209.json`,
   repin to the new build; require `cloudedborn: born-second-pass world \S+ n=[1-9]` (census job, after Play) and
   `born-second-pass armed .* pending=True`; forbid `household-born`, `household-held-born`, `born-second-pass threw`, `census differs`
   on second-pass lots; regexCases for each. Dry-run.
3. EA: `git fetch dev bugfix/ea-travel-home-1209` (a harness cherry-pick is landing), rebase/merge into
   `feature/ea-second-mark-1209` (worktree `../s3m-ea-secondmark`, junction present), cherry-pick the code commit from the Steam
   branch. Build with EA 1.69 refs (`TS3_REF_DIR` assemblies-ea169) `--tag clouded-1208l-ea169-sp-fix2d-sm --on <fix2d's 52 keys>,kCloudedSecondMark`;
   register ts3fixes + asi / ini / agent (same bytes as fix2d) as `clouded-1208l-ea169-sp-fix2d-sm`.
4. EA queue `clouded-second-mark-1209-ea.json`: a store world census + sweep (n>=1), Egypt census with travel (armed, n=0 or only
   houseboats, no `household-born`); dry-run with `TS3_MACHINE=ea-laptop TS3_LAUNCH=ea`. Mark RUN FIRST (correctness).
5. selftest-all (`env -u TS3_EXE`) 0 FAIL, commit, push both branches.

## Risks for Rodney
- Next load of the world file: NPC / vacant homes born while the household is unknown again; the chosen home pages in through
  §38 G10 / Lot.MoveIn / Play Flow (the pre-§167 home-world path). The census sweep exercises it.
- If EA changes NPC homes between world start and Play, `skipped-changed` eats the gain (docs/51 §741 says how to read it).
