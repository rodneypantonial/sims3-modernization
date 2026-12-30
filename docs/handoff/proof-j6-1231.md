# proof-j6-1231: J6 aged-lot clouding proof

Job `cloud-j6-aged-sv` (tools/harness/repros.json), queue `tools/harness/queues/proof-j6-1231-ea.json`, pin clfinal1231d-ea169. Not run. About 25 min (estimate).

## Switch to evidence
| Switch | Evidence |
|---|---|
| kCloudedCatchUp | lot line with a non-none `mechanisms=` (Plant.EvaluatePlantGrowth), CloudedCatchUp.cs:383 |
| kCloudedCatchUpSeasonJump | `season-skip=[1-9]`, CloudedCatchUp.cs:211, 385 |
| kCloudedCatchUpFishingSpots | `Fishing...:n` in mechanisms, CloudedCatchUp.cs:326-328 |
| kCloudedCatchUpCoopEggs | `coops=n coop-eggs=n`, CloudedCatchUpCoop.cs:51-57 |
| kCloudedCatchUpCost | `slices=n` (off prints `cost=off`), CloudedCatchUp.cs CxCostTail |
| kCloudedHolidayLights | `holidaylights in ... reapplied` / engine kept, CatchupTimed.cs:85 |

## Not proven by this job
| Switch | Why | Smallest log line needed |
|---|---|---|
| kCloudedCatchUpFireDamp | no fire forced on the lot | none needed (`fires-out=` exists); needs a way to start a fire on the picked lot |
| kCloudedCatchUpFishTankDirt | no fish tank on the picked lot, no catchupplace hint for it | place op for a tank |
| kCloudedCatchUpPlausible | only visible when a cap bites (`never-skip=`) | count of damped alarms, CloudedCatchUp.cs:268 |
| kCloudedCatchUpStaleOnce | `stale-skipped=` only if a daily alarm falls outside its span | none; not forced |
| kCloudedCeCatchUp | no cause-effect spawner lot forced | none (`ce-catchup` at CloudedSpawnerSweep.cs:78) |
| kCloudedNpcParty | party host home is not forced to be out | none (`npc party home` at :140) |
| kCloudedShopStock | logs nothing | DiagLine at CloudedSpawnerSweep.cs:130 |
| kCloudedSmallReplays | needs a lot with DigitalFishTank, ClothingPedestal or MinorPetBirdLarge | count line in CbSmallReplay |
| kCloudedSpawnerCatchUp | lot may hold no ObjectSpawner | none (`ObjectSpawner.TriggerSpawn:n`) |
| kCloudedWildflowerSkip | needs spring and a born lot at the head of EA's list | none (`wildflower skip` at CloudedSpawnerSweep.cs:92) |

## Open points
- Unverified in game: the coop needs the Store coop package (else the job goes HOLLOW at `catchupcoop`); the Sunset Valley pick lot having fishing spots (sibling season-jump requires it); holiday-lights ops on Sunset Valley (sibling runs Bridgeport).
- Ticks past the first page-in: the lot is paged in once before the coop is placed, then re-clouded.

## Checks
- `repro-wiring-selftest.ts` without arguments exits 2 as usage only. With `--self-check`: ok, 38 cases, rc 0.
- Camera: distance now measured (step with `farFrom`, 700 m for eye and target against the `lot_info` centre, else HOLLOW). The open point above is closed in code, unverified in game.
