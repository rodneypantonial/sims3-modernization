# Handoff: EP-A holders follow-up (B2/B3/A03) (2026-12-05)

Branch `gaps/holders-epA-1205`, worktree `.claude/worktrees/holders-epA-1205` (no game-copy junction: build with
`TS3_REF_DIR=<main>/game-copy/assemblies`). Lever 1 merged. Design and status: docs/370 §47.1.

Done: B3 stored venue type (managed + native mask), B2 tomb replay + save guards (pins kept), A03 log, self-tests, builds
staged in main `game-copy/` as `ts3fixes.package.clouded-epA-1205` and `ts3native.asi.clouded-epA-1205`.

Left, in order:
1. Native selftest: `native/ts3native/build.cmd <out>` failed twice on the unrelated `g_ufTestLateQ` timing assert while chains
   ran (machine load); rerun on a quiet machine, then register `native.clouded-epA-1205` (sha256) with `tools/builds.ts add`.
2. Register `ts3fixes.clouded-epA-1205` with the code commit (`node tools/builds.ts add build/ts3fixes-on-kCloudedBorn-kCloudedVacant-kCloudedVenues.package --name ts3fixes.clouded-epA-1205 --commit <sha>`).
   Read-back: the tuning in the package (kCloudedBorn, kCloudedVacant, kCloudedVenues True) is checked by queue.ts via tuningDigest.
3. Queue `tools/harness/queues/clouded-epA-1205.json` from `clouded-lever1-1205.json`: Moonlight Falls + Twinbrook new game
   collect-all, both pins of the new builds, soft steps on `venue-type mark .* equal=no` (count must be 0),
   `venue-type page-in .* equal=no` (0), `venue-type set from list` present, `active-lot at world-start` present; festival
   trigger only if the harness can force one (none found yet). Dry-run.
4. Offline rescan: `node tools/clouded-world-scan.ts --decomp <main>/game-copy/decompiled --atlas <IdeaProjects>/boundless-atlas`
   with the venues column; untagged lots count as born when venues are on (B3 lifts them when the live equality holds).
5. B4 (~1 h): pre-hook `InWorldSubState.PlaceLotWizardCheck`, `CbPageAll("festival", false, null)` before it; marker RP
   `UpdateSeason(false)` after page-in to lift `SeasonalLotMarker`.
6. Tomb pins lift (after the lever 3b travel op exists): drop TombRoomMarker / KeystonePanel / TreasureSpawnPoint pins and the
   tomb half of `kTombOrShell`; travel repro to China/Egypt/France; compare fog, explored rooms, keystones vs vanilla.
