# Function names lane E: settle handoff (2026-12-24)

Work folder: `game-copy/ghidra-names-a/work` (gitignored). This file is untracked and not committed; move it to the lane E branch. The final `fn-names-lane-E.csv` is NOT written and `lane-E-RESUME.md` is NOT updated: the context cap stopped the step. All decisions are below.

Second namer: `lane-E-second.csv`, saved before the draft was opened, read-only since (sha256 starts d7eb740c). 12 targets: same meaning 11, other meaning 1.

## Confirmed (10)
Comment = draft comment with the tag `[verified: own string + body]`.

| Address | Name | Second namer | Conflict |
|---|---|---|---|
| 0x00AB1030 | LoadSaveManager_Save | LoadSaveManager_SaveGame | symbols.csv: Save_Native, same meaning |
| 0x00AB14B0 | LoadSaveManager_Load | LoadSaveManager_LoadGame | none |
| 0x00C6CC40 | WorldManager_SaveWorldFile | same name | none |
| 0x00C678D0 | WorldManager_LoadObjectManagers | same name | OPEN: symbols.csv and docs/38 say WorldManager_LoadLots |
| 0x00B57F20 | PlatformManager_UpdatePlatformObjects | PlatformManager_CreatePlatformObjects, same behaviour described | none |
| 0x00B6D8F0 | PoolManager_UpdatePoolObjects | PoolManager_CreatePoolObjects, same behaviour described | none |
| 0x00C7BF70 | World_FindPlaceOnRoadOffScreen | FindPlaceOnRoadOffScreen | symbols.csv adds `_plan`, same meaning |
| 0x00AAF4B0 | World_FlushDirectoryFiles | FlushPathToDisk_Recursive | symbols.csv: FlushFolderFiles, same meaning |
| 0x00ACE0D0 | Lot_LoadObjectLayer | same name | none, symbols.csv has it too |
| 0x00B10AB0 | MiscLotUtils_FindGoodLocation | same name | none |

## Unnamed (20)
- 0x00C64630: disagreement. WorldManager_LoadObjectManagersOldVersion against WorldManager_LoadGlobalLayer. docs/105 and docs/39 are closer to the first.
- 0x00B41120: both read a test for blocking footprints, but the string is only a buffer tag and "blocking" is a guess (rule 1, as 0x0083B3A0 in lane B).
- 0x00C6CF80: read. Strings in the exe: ScriptCore.LoadSaveManager, OnObjectGroupsPreLoad (0xC6D1AE), OnObjectGroupsPostLoad (0xC6D36E). Proposal WorldManager_LoadWorld, one namer, NOT blind (name seen in facts2.tsv first); symbols.csv has the same name.
- 0x00940430: read. Advances the pose by a time step and applies root motion. Proposal Animation_UpdateRootMotion, one namer; symbols.csv: RigPose_Update.
- The other 16 keep the draft comment. Conflicts: 0x00C8EC50 has the placeholder ThumbnailManager_BuiltCompositors__h5, but it is a resource key lookup (docs/140, docs/671); 0x00C6BCC0 WorldManager_LotRebuildCaller is a caller name; 0x00AAC090 FootprintRefVec_ReleaseRange, no footprint noted in the draft. The rest showed no contradiction, compared through the draft comments only.

## Checks
- laneE.log "names left 2": false hit, the union field `s` in 004F35B0.c and 004E3380.c, both not targets.
- All 30 addresses: no hit in native-call-names.csv or docs/04.

## Left to do
1. Write `fn-names-lane-E.csv` (columns as docs/data/fn-names-lane-C.csv, 30 rows) and update `lane-E-RESUME.md`.
2. Decide the name of 0x00C678D0.
3. Blind second namer for 0x00C6CF80 and 0x00940430.
4. Search docs for own game tests of the unnamed functions (rule 1, second point); only short hits by address were seen.
5. Copy to docs/data/ on the lane E branch, commit, regrade earlier names (rule 6).
