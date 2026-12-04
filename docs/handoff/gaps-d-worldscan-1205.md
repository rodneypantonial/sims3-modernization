# Handoff: gaps D world scan (2026-12-05)

Branch `gaps/d-worldscan-1205` (from `gaps/clouded-1205`), worktree `.claude/worktrees/gaps-d-1205`. Stopped at the context cap.

Done: `tools/clouded-world-scan.ts` (+ `--self-check`), `docs/data/clouded-world-scan-1205.csv`, `docs/data/clouded-seen-classes-1205.txt`,
docs/370 §39. Run: `node tools/clouded-world-scan.ts --decomp <main>/game-copy/decompiled --atlas <boundless-atlas checkout>
--seen docs/data/clouded-seen-classes-1205.txt --out docs/data/clouded-world-scan-1205.csv` (SCAN_TOP=N prints N ranked classes).
Occupancy needs the Atlas `tools/lot-census.ts` parseStream (imported at run time, not copied).

Open, in order:
1. Calibrate on IP (`clouded-bp-rerun6-1205-...-ip-clouded-p2u-2142-ts3native.log` in `.claude/worktrees/clouded-born-mark-1204`):
   37 lots refused in game read yes offline. Causes: households not in the world OBJS stream (find where premade households
   live: world `.nhd`-like resources or Bin households), houseboat lot flag (`mbIsEP10HouseboatLot`, search the lot record and
   per-lot resources of the `rules: houseboat` lots), rabbit holes missed by the class walk (dump the classes of
   `0x08F300557D13E920`). Compare script: per lot id, CSV `would_born` vs log `marked`/`refused`.
2. Repeat the compare on BP and SV logs.
3. Coordinator ask: group unseen classes by base class / interface / world-start hook aligned with gap A's rule table
   (`gaps/a-catalogue-1205`); the tool already has `family()` and `flags()`.
4. Store worlds (Riverview, Barnacle Bay, Hidden Springs, Lunar Lakes, Lucky Palms, Sunlit Tides, Monte Vista, Aurora Skies,
   Dragon Valley, Midnight Hollow) are not installed: scan once Rodney installs them (the tool picks up `InstalledWorlds` only if
   `--worlds` is extended; today it reads the install tree).
