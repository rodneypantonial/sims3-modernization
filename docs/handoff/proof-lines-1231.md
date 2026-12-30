# proof-lines-1231: log lines that prove clouding ON switches did their work (part one)

Base `60c113beb5` (merge/clouding-final-1231). Part two (keep rules, re-cloud counts, far counts) not started. Code read only; nothing run in game.
Lines through `ShortcutLog` alone reach the log only with the ds trace on; those below also use `DiagLine`/`CbDiag`, except where noted.

| switch | line pattern | where (mods/ts3fixes/src) | what makes it appear | new |
|---|---|---|---|---|
| kCloudedSaveQueue | `save-barrier: queued behind the running save` (ShortcutLog only); also `save-barrier: .* waited for another save ms=` | DisposeSpread.cs:301, CloudedSaveBarrier.cs:491 | second save asked while one runs | no |
| kCloudedSavePageInFirst | `cloudedsaveload: save retry tries=\d+ .* pagein-first paged=[1-9]` (ShortcutLog only) | CloudedSaveGuard.cs, SgRetry end | non-travel, non-move save pages in at least one out lot | yes |
| kCloudedSaveLoad | `cloudedsaveload: hold lots [1-9]\d* objects` | CloudedSaveLoad.cs:224 | save load with deferred lots | no |
| kCloudedTravelHold | `travel-hold: hold .* left=` then `travel-hold: go .* tries=` (`STUCK` = released anyway) | CloudedTravelHold.cs ThHold | a trip with lots out | no |
| kCloudedTravelHoldTraveler | `travel-hold: traveler released sims=` / `travel-hold: traveler home released` | CloudedTravelHoldTraveler.cs ThTrHold, CloudedTravelHold.cs ThHomeRun | NRaas Traveler trip out / home with work to do | yes |
| kCloudedRecordSkip | `recskip: player skipped=[1-9]` | CloudedRecSkip.cs:245 | records skipped at load, live unpaused mode | no |
| kCloudedGraveLookup | `gravelookup: lot=0x.* result=paged-in` | GraveLookup.cs:83 | grave lookup for a held urn | no |
| kCloudedAlarmPark | `clouded-alarmpark: kCloudedAlarmPark fired-once n=` (first 5) | CloudedCatchUp.cs fire delegate | page-in catch-up fires a parked lot-local alarm | yes |
| kCloudedBornIdentity | `clouded-identity: kCloudedBornIdentity compared n=\d+ lot=0x` (first 5) | CloudedBorn.cs after FpPageIn (~2589) | page-in of a lot with a mark set | yes |
| kCloudedEpVenueRecloud | `cloudedborn: ep-venue recloud queued=` | CloudedBorn.cs:2763 | EA placement returned on a new game | no |
| kCloudedBornScriptState | `bornscript: lot=0x.* bound [1-9]` | CloudedBornScript.cs:201 | page-in of a lot with held script state | no |

Not checked: that native `[Clouded] SaveLoad=1` and `RecordSkip` reach the installed ini (ts3native.ini has `SaveLoad=1`; clouded.cpp:5211 defaults it to 0 when the key is missing; the plan saw `SaveLoad=0` live, cause unknown).

## Part two A: keep rules (18 switches)

All lines below are `CbDiag`/`DiagLine` (written without the ds trace). `rules` line: one per lot marked by the common mark loop (longest form under 470, never split), zero counts left out.

| switch | line pattern | where (mods/ts3fixes/src) | what makes it appear | new |
|---|---|---|---|---|
| kCloudedVacant, kCloudedOwnables, kCloudedKeepObjects, kCloudedKeepVehicles, kCloudedKeepRoleSets, kCloudedKeepGangways, kCloudedFutureReplays, kCloudedNamedWarpTargets, kCloudedTombs, kCloudedFestivals, kCloudedDiveSites, kCloudedBeaches, kCloudedTombTreasure, kCloudedShellRecord | `cloudedborn: rules lot=0x.* (vacant\|ownables\|keepobj\|vehicles\|rolesets\|gangways\|futurereplays\|namedwarp\|tombs\|festivals\|divesites\|beaches\|treasure\|shell)=[1-9]` | CloudedSpecial.cs CbRulesLine, called in CloudedBorn.cs after Mark | the rule handled something on a marked lot (object count; vacant, divesites, beaches, shell are 1 per lot) | yes |
| kCloudedTombKeys | `cloudedborn: adventure keys marked lot=0x.* keys=[1-9]` | CloudedSpecial.cs CbSpecialMarkKeys | a marked tomb lot carries adventure keys | no |
| kCloudedSpawners | `cloudedborn: vacation pre-spawn lot=0x.* spawners=[1-9]` | CloudedReplay.cs CbVacationPreSpawn | page-in of a born vacation lot with spawners | no |
| kCloudedHorseJump | `cloudedborn: horsejump linked lot=0x.* links=[1-9]` | CloudedReplay.cs CbLinkHorseJumps | page-in links at least one unlinked jump pair | yes |
| kCloudedDestroyGate | `cloudedborn: destroy-gate kCloudedDestroyGate deferred n=` (first 5 per process) | CloudedVenues.cs DgLine | a page-in or flush ask inside one of our own destroys waits (also needs kCloudedNativeEventDefer) | yes |

Limits: houseboat units are marked in CloudedHouseboats.cs:375 and get no `rules` line. `keepobj` = rabbit-hole and role-giver objects; urnstone and weather stone belong to other switches. `horsejump` also counts links made on a new game.

Part two B (re-cloud counts) and part three (far counts) not started.
