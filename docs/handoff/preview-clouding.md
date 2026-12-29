# Preview: lot clouding and far Sims on, except the parts listed as off (branch `preview/clouding-all-on`)

This is a **preview for testing, not a release**. It has not been proven in game. Expect problems.

## What is in it

- Source commit: `8cb94ce3cb5b7efcc6e5e055f49846a3c12365bd` (private development repository). Its product code and package are the same as `477e66c778`; only tests and test data differ. On this repository: see the branch tip.
- Clouding and far Sims are on, except the parts listed as off under "What is on and what is off".

## What is on and what is off

These are the defaults you get when you build this branch. `k...` names are tunings in `ts3fixes.package`. Names with a `[Section]` are in `ts3native.ini`. The other names are script switches in `ts3fixes.package`.

**On**

- Clouding: lots that start clouded (born), vacant lots, venues, resorts, houseboats.
- Clouding: lots cloud again after use (re-cloud), page-in, catch-up, save, travel, rabbit hole hold and live.
- Far Sims: `farfirst` with `farhold` and `farsimring`; far scene, view, walk, career, buffs and search. `kFarHold` and `kFarSimRing` say `False` in the package, but `farfirst` turns both on.

**Off, not proven in game yet**

- Far objects: `farobj`, `farobjlight`, `farobjshadow`, `farobjlot`, `farobjlotshadow`, `farobjapply`, `farobjfire`, `farobjpulseprobe`.
- Occult Sims: `farsimoccult`. Its type mask (2147485189) still lets Mummy, Vampire, Witch, PlantSim and alien Sims go far.
- Far Sims: `farsimplace`, `farsimvisitlive`, `farsimprebuild`, `farsimloadbatch`, `farsimdrift`, `farsimrecord`, `farsimreplay`, `farsimchild`, `farsimbeeper`, `farwakenosim`, `unloaddesimhomewake`, `unloaddesimfarblock`.
- Clouding: `kCloudedTokenPrune`, and in `[Clouded]`: `RabbitHoleCloud`, `CarrySaveArmed`, `OffloadReadPool`, `OffloadReadPage`.
- Lots: `kFarthestLotSorted`, `kKickOutOffLot`, `kKickOutOffLotHh`, `kWildLotSkip`, `kSocialWorkerOnLot`, `kAutoMoveLotPick`, `kAutoMoveLotPickHh`, `kLotEntryPet`, `kHorseLotEntry`, `[LotStream] Enabled`.
- `[Clouded] BesideSkip` is 0 on EA app 1.69 and on retail. It is 1 on Steam.

**Off on purpose**

- `farsimshadow`: it made other Sims fade out. Two fixes are in, but there is no game proof yet.

**Off, not enabled in this preview**

- `farsimvisit`, `farsimvenue`, `farsimwork`, `farsimtrace`, `kCloudedHomesAtLoad`, `kCloudedVenueRunGate`, `[Far] Sidecar`.
- `[Clouded] PageInRequests`: it needs a change in Apex Radiance (PR 215) first.
- We have no recorded reason for these: `kCloudedGenericProducers`, `kCloudedGenericDecay`, `kCloudedGenericProcesses`, `kCloudedHomesKeepOccupied`, `kSeasonImposterCold`.

- Only for measuring or tests: `kCloudedPinUnderRe`, `kCloudedPageInCost`, `kCloudedSaveMergeMeasure`, `kCloudedSaveRefuseShort`, `kCloudedVisitorCensus`, `kCloudedUrnTestOps`, `kFarHoldShadow`, `kFarFo6Oracle`.

Please leave the parts that are off as they are, except to test one of them on a copy of a save: [what to test](../CLOUDING-PREVIEW-TESTING.md), part 2.

## Get and build

```
git fetch origin preview/clouding-all-on
git switch preview/clouding-all-on
```

No builds are in git. You need your own game and the tools listed in [docs/BUILD.md](../BUILD.md) (Node 22.18+, MSVC x86 build tools, the .NET Framework C# compiler, script DLLs extracted once from your own game).

```
native\ts3native\build.cmd
node tools/setup/build-fixes.ts
node tools/harness/build-agent.ts
```

The first builds `ts3native.asi` and `ts3native.ini`, the second `ts3fixes.package`, the third the test agent (only needed for queues). Install as docs/BUILD.md says. `build.cmd` finds Visual Studio 2019 or newer by itself. EA app 1.69 players: docs/BUILD.md is written for Steam. Extract the script DLLs from your own EA install, build the package against those, and do not use a Steam-built package.

Queues need your own test saves (none are in git) and docs/TESTING.md. Check a queue without the game: `node tools/harness/queue.ts <queue> --dry-run`. A queue that names a `fixesBuild` or a build sum will not match your own build.

## What to test first

Tests per feature, with the commands and what a PASS looks like: [docs/CLOUDING-PREVIEW-TESTING.md](../CLOUDING-PREVIEW-TESTING.md).

Please test on copies of your saves.

1. Load a copy of your save, play 15 minutes with several households in town, save, quit, load again. Count your households and look at their lots.
2. Save while Sims are walking somewhere, then load that save.
3. Visit community lots and other houses; leave, return, save, load.
4. Travel or take a vacation (resort too, if you have it) and come home.
5. Move a household in and out.

## Known issues

None of the fixes in this build has had a game run on this build.

| What | Status |
|---|---|
| Visited lots clouding again after you leave | untested: no passing game test yet |
| A save made while a Sim is checking a route could reset that Sim's task at each load | known fault; a fix is in, untested in game |
| Resort staff on clouded resorts | a fix is in; it has not been tested in game |
| Lots with service or role Sims, or unicorns, may stay loaded ("held") | untested; holding is intended where a Sim type is not ready |
| Far street walkers on the EA app version | known fault |
| An NPC visit can be cancelled when its destination lot clouds | known fault |
| After a failed load in the family picker, the game's own picker can stay hidden | found by reading the code; not run in game |
| Repair of a damaged lot | a repair is in; there is no game proof yet that it works |
| After a save, clouded lots may stay loaded for minutes or longer, and new tries to cloud them get cancelled. No loss of save data seen. | a fix is being built |
| Clouding a big lot during play can freeze the game for about 0.5-1 s. A festival lot with 734 objects froze it for about 2 s in one frame. | known |
| Leaving the world can freeze the game for about a minute after the save is written (63-73 s measured). v0.3.7 does this too. | known |
| On a full disk a save can still fail. The older save is kept. | known |
| If a save hangs for 10 minutes and another save is waiting, the waiting one goes ahead. If the stuck one wakes up later, it is not written and the game says "This save was not made. Save again." | known; a fix is planned |
| In rare cases the game says that a save was not written. The old save stays. Save again before you quit, and keep some disk space free. | found by reading the code, not by a run; a fix is planned |
| Family switch: a family without a body in the world gets one first. If nobody of it can get one, the old family stays active, with a notice. | not run in game |
| If you evict a neighbour household in Edit Town while one of its Sims is far away, that Sim may still walk around in town. | Found by reading the code, not seen in the game; a fix is ready for the release. |
| The note that lists saves that did not go through can lose lines when it gets long. | known |
| Far Sims who lose their body | a fix is in; not proven in game |
| A player's opportunity keeps its lot loaded. Clouding of lots with other Sims is not in this build. | expected |
| The native part reports version `0.36.379-clrel1228`, the same text as an older build. | tell builds apart by the sha of the branch |

## Reporting

Open an issue with: what you did, what you saw, game edition and version, the sha of the branch you built (`git rev-parse HEAD`), `ts3native.log`, and for a queue its name, the job id and the verdict line. Do not attach game files. Say if a save is damaged, and keep that save.
