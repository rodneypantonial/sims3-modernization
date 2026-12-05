# Handoff: map tags design C (gaps/maptag-c-1205, 2026-12-05)

Branch `gaps/maptag-c-1205` (on `gaps/rh-live-1205`), worktree `.claude/worktrees/maptag-c-1205`. Design and state: docs/370 §62.
Switch `kCloudedMapTags` (off). Build `ts3fixes.clouded-maptag-1205` (builds.json; package built with
`--on kCloudedBorn,kCloudedVacant,kCloudedDesimStub,kCloudedOwnables,kCloudedReaderProxy,kCloudedRabbitHoleHold,kCloudedRabbitHoleLive,kCloudedRabbitHoleDeferredQuery,kCloudedMapTags`),
native `native.clouded-rhquery-1205` (unchanged). Not run in game.

## Left for the next agent (stopped at the context limit)
1. Queue `tools/harness/queues/clouded-maptag-1205.json` (SV + BP; copy `clouded-rhquery-1205.json` and its repros
   `clouded-rhquery-sv/bp`, swap the build to `ts3fixes.clouded-maptag-1205`, add `kCloudedMapTags` to the settings read-back
   regex + regexCases). Steps after the rabbit-hole rows are out: `MapTagManager.Reset` on the active manager (reflect_call, as a
   household switch does) -> `maptagstats` (expect `clouded >0 added >0 pageins 0`, rhqstats `maptag reset (records)` page-in 0);
   enter / leave camera map view 3x (`CameraController` map-view toggle) -> `maptagstats` pageins still 0; `maptagprobe` -> line
   `real=True clouded=False` and log `maptag: unknown caller asm=` present; re-cloud a rabbit-hole lot (when the recloud branch is
   in) -> `maptagstats released >0`, then page-in -> `reattached >0 dangling 0`; `scriptErrorsMax 0`, household-untouched check.
   Dry-run it (`node tools/harness/queue.ts --dry-run`), mark NOT ARMED.
2. docs/370 §62.3: grep the local NRaas copies for `MapTag`, `MapTagManager`, `.Target` and list what they read (read/cite only).
3. Integration: the pre-save page-all must call `MtSweep()` (else a save could write a clouded tag with a null target); fold `sMt`
   into the §58.3 catalogue (`kCustom` entry `maptag`) at the identity merge.
4. Native selftest not run (a game job was running); native is unchanged on this branch.
