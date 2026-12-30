# Handoff: stereo-keep-1229 (2026-12-29 PHT, not run in game)

Done: slice-absorb and takeout-endframe merged; builds stereo-keep-1229c-ea169 (asi, fixes, agent); queue
`stereo-keep-rerun2-1229-ea` repinned with the ring-off job; dry run exit 0 (docs/405 §36.1).
Next: gate slot, then run. Mutants for the two `// mutant:` markers at `DeferEndScan` not run (lanes are refused by
hook); the merger runs them at the fold.

Suites on 1229c tree: recloud, cloudedsliced, slicequeue all exit 0.
Gate base: 108ae5a2e (merge-base with merge/clouding-final-1229; its tip 319cbc4ef is not in this branch).

## Step 1 (2026-12-30): lists kept for a new game on the same world

`CbMarkDataFor` (`CloudedBorn.cs`): a new game that is not a trip keeps the lists when `World.GetWorldFileName()` matches the marked one, and takes them over (`sCbMarkGuid = game`). Saved loads, trips and other worlds behave as before. One log line per world load: `cloudedborn: mark lists kept|dropped n=...`. Tests: `tools/selftest/bornreview`.

`bugfix/stereo-matrix-1230` pins the old 1229c packages.

## Step 2 (design only): mark lists are lost at a game restart

Verified by code read: native writes its skip list to disk (`ClReadList` / `ClListPath`, clouded.cpp:1959) and `CbWorldLoaded` marks only when that list is empty (`n == 0`, never on a save load). `sCbMarkNoScript` is a static dictionary filled only by the mark (`CloudedBorn.cs`, `CloudedHouseboats.cs`), `sCbEnsureBase` only by a page-out of this session. So after a restart `CbEnsureBase` returns -1 ("via=none") and a born lot with script-less objects is held. Not measured in game.

Design (needs a sidecar format change, so not built):
- One optional row per lot in the born list and the per-save manifests: lot id, script-less count the mark read (kept beside the list, never in the save). Versioned by the list's existing header (world file size and time); a new row tag, so older builds ignore it (check `ClParse*` skips unknown tags before building).
- New native ops: set the count after `CbMark` / houseboat mark, get it by lot id. The count travels with the row into manifests written at save, and with the saveload defer list.
- Managed: `CbEnsureBase` order is recloud, mark (memory), sidecar (`via=list`), none. A missing row stays -1 (unknown), never 0.
- Lists written before this stay unknown until the world is marked again.
- Tests: native parse round trip, missing row, stale world version; bornensure for the order.

## Left to do (agent stopped at its context limit, 2026-12-30)

- Lane suites: all `tools/selftest/*/run.ts` that name `CloudedBorn.cs` (only bornreview is confirmed green).
- Build ts3fixes: Steam 1.67 = `node tools/setup/build-fixes.ts` with its default refs; EA 1.69 = `TS3_REF_DIR=game-copy/assemblies-ea169`, absolute `TS3_BUILD_DIR`. Register with lineage `clouding-release`, repin. The asi did not change.
- Write `tools/harness/queues/stereo-keep-rerun3-1230-ea.json`: stereo-kept (first), stereo-due, stereo-takeout-capped-ringoff, stereo-kept-off; each `logRequire` `^ts3fixes: cloudedborn: mark lists kept n=[1-9]` and `logForbid` `cloudedborn: ensure-held .*via=none`; dry-run, test-audit gate mode with base 90ce382b7553992bed774a3dc53fe87c1bc114fc.
- `tools/harness/queues/stereo-keep-ab-1230-ea.json` is untracked and not needed; a delete hook refused removing it.
