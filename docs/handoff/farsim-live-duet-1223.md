# Handoff: Duet far-Sim liveness stack (merge/farsim-live-duet-1223, 2026-12-23)

Base: merge/third-fold-1223 `361fce8da4`. Merge commit `81d70227ea`. Not gated, no TIMING run, nothing run in game.

## Why it was missing
Forgotten. Rodney 12-21 asked for a second fold of the six `duet/farsim-live-*` branches (also `clouding-fold-1221.md`, "Next"). The second fold took other Duet lanes and no record rejects these.

## In
`duet/farsim-scntake-fix-1222` @23f479a4c, a linear stack: view-scene, walk-cars, lease-group, act-packs, yard, schoolbus, ScnTake fix (review PASS, PR #3 7951505967).

## Resolutions
- FarChildBeeper counters moved 9831-9832 to 9588-9589 (farview holds 9831-9837). `registry-reservations.json` and `docs/registry.md` updated; 9998+ free.
- Fixes.cs merged with LF on all three sides. repros.json merged row-wise (ours + 10 rows, no row changed or lost).
- PatchHandlers switch list, FarSimShadow frame call, Instantiator tunables, proven-fixes, PLAN.md: both sides.
- Two `probe-out/mutation` records dropped; placeholder user paths in three queues changed (pre-commit).

## Switches (all default OFF, none game-tested)
farview, farscene, farwalk, farviewcars, farscenelease, farscenegroup, farsceneact, farscenepacks, farsceneyard, farschoolbus.
Evidence: self-tests and a compile/CI pass on the Lenovo host only (PR #3 7839674778, 7907045037: no game run).

## Build and tests
ts3fixes compiles against EA 1.69 assemblies; native `build.cmd` and its selftest ok (farview's native query was marked "[not compiled]" upstream). ts3agent not built (only change: switch names). No set registered, no queues repinned.

## For a rule review (not done)
- Save data: `FarScene.cs` `ScnTake` destroys a Sim and writes a far record; `ScnSaveFlush` runs from `FpSaveFlush` before EA writes. Known follow-up at `FarScene.cs:334`: two throws inside the save flush can leave a description with no Sim in that save.
- Save flush also removes our school bus and cars (`FarSchoolBus.cs`, `FarWalk.cs`).
- Household: `FarSceneCore.Hold`/`HoldNear` (80 m), spot 3 m from household Sims, scope checks in the take; new go-live rule 2 reason `scene` (in view at opacity 0).
- The take predates the third fold's take rules (odd-role and child checks); compare them.

## Selftest
`selftest-all.ts --base 361fce8da4 --defer-timing`: 118 PASS, 1 FAIL (`interaction-sweep-report --self-check`: repros.json rows after the `sweep-*` block). Rows moved; that check run alone passes. The whole set was not rerun after. TIMING deferred. No background run left alive.
