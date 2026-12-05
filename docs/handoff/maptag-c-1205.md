# Handoff: map tags design C (gaps/maptag-c-1205, 2026-12-05)

Branch `gaps/maptag-c-1205` (on `gaps/rh-live-1205`), worktree `.claude/worktrees/maptag-c-1205`. Design and state: docs/370 §62.
Switch `kCloudedMapTags` (off). Build `ts3fixes.clouded-maptag-1205` (builds.json; package built with
`--on kCloudedBorn,kCloudedVacant,kCloudedDesimStub,kCloudedOwnables,kCloudedReaderProxy,kCloudedRabbitHoleHold,kCloudedRabbitHoleLive,kCloudedRabbitHoleDeferredQuery,kCloudedMapTags`,
staged as `game-copy/ts3fixes.package.clouded-maptag-1205`), native `native.clouded-rhquery-1205` (unchanged). Not run in game.

## Done (second pass)
Null cases (§62.6: retries + session pin, worker abort), save hook (§62.5), mod readers (§62.3), EA draw point at re-cloud,
harness ops `maptagreset` / `maptagpos-base` / `maptagpos`, queue `tools/harness/queues/clouded-maptag-1205.json` + repros
`clouded-maptag-sv/bp` (NOT ARMED, dry-run clean).

## Left (docs/370 §62.7)
1. Born-record tag height: native `Mark` op 9 (EA draw point x/y/z per rabbit-hole record), backward-compatible parse, native
   selftest, then make the `maptagpos` step hard.
2. Shells on clouded lots: same pattern; serve `ShellMapTag.LotId` (reads `Target.LotCurrent`) first (Tagger reads it).
3. City Hall tags at every Reset still page City Hall lots in: serve from the record when exact.
4. Re-cloud keeps the tag: add the steps once the re-cloud branch (gaps/f2-recloud-desim-1205) is in.
5. Fold `sMt` into the §58.3 identity catalogue at the identity merge.
