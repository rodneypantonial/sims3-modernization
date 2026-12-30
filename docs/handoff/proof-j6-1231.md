# proof-j6-1231: J6 aged-lot clouding proof

Job `cloud-j6-aged-sv` (tools/harness/repros.json), queue `tools/harness/queues/proof-j6-1231-ea.json`, pin clfinal1231d-ea169. Not run. Job `cloud-j6b-ce-ol` added. About 33 + 15 min (estimate).

## Switch to evidence
| Switch | Evidence |
|---|---|
| kCloudedCatchUp | lot line with a non-none `mechanisms=` (Plant.EvaluatePlantGrowth), CloudedCatchUp.cs:383 |
| kCloudedCatchUpSeasonJump | `season-skip=[1-9]`, CloudedCatchUp.cs:211, 385 |
| kCloudedCatchUpFishingSpots | `Fishing...:n` in mechanisms, CloudedCatchUp.cs:326-328 |
| kCloudedCatchUpCoopEggs | `coops=n coop-eggs=n`, CloudedCatchUpCoop.cs:51-57 |
| kCloudedCatchUpCost | `slices=n` (off prints `cost=off`), CloudedCatchUp.cs CxCostTail |
| kCloudedHolidayLights | `holidaylights in ... reapplied` / engine kept, CatchupTimed.cs:85 |

## Forced since (2026-12-31, unverified in game)
| Switch | Trigger | Hard line (queue logRequire) |
|---|---|---|
| kCloudedNpcParty | CloudedSpawnerCheck party (born hosts, game-2 hold) | npc party home paged=1 |
| kCloudedWildflowerSkip | spring + wildflower + pagein-due | wildflower skip n>=1 |
| kCloudedSpawnerCatchUp | none: page-in of any born spawner lot | ObjectSpawner.TriggerSpawn:n |

Risks: the trigger steps are soft, so a trigger that fails shows as a missing required line (FAIL, not HOLLOW). Unknown in game: lot centre tile may not burn; re-cloud may refuse a burning lot; Sunset Valley may have no born spawner lot.

## Not proven by this job
| Switch | Why | Smallest log line needed |
|---|---|---|
| kCloudedCatchUpPlausible | only visible when a cap bites (`never-skip=`) | count of damped alarms, CloudedCatchUp.cs:268 |
| kCloudedCatchUpStaleOnce | `stale-skipped=` only if a daily alarm falls outside its span | none; not forced |
| kCloudedShopStock | logs nothing | DiagLine at CloudedSpawnerSweep.cs:130 |
| kCloudedSmallReplays | needs a lot with DigitalFishTank, ClothingPedestal or MinorPetBirdLarge | count line in CbSmallReplay |

## Open points
- Unverified in game: the coop needs the Store coop package (else the job goes HOLLOW at `catchupcoop`); the Sunset Valley pick lot having fishing spots (sibling season-jump requires it); holiday-lights ops on Sunset Valley (sibling runs Bridgeport).
- Ticks past the first page-in: the lot is paged in once before the coop is placed, then re-clouded.

## Checks
- `repro-wiring-selftest.ts` without arguments exits 2 as usage only. With `--self-check`: ok, 38 cases, rc 0.
- Camera: distance now measured (step with `farFrom`, 700 m for eye and target against the `lot_info` centre, else HOLLOW). The open point above is closed in code, unverified in game.

- 12-31 checks: repro-order-check, fixes-require, queue.ts self-checks ok; test-audit --at write rc 0; queue dry-run both jobs OK, reach 0 errors. selftest-all not run.

## Aged-lots audit fixes: NOT APPLIED yet (stopped at the context cap, no code or queue edited)
repros.json does not round-trip through JSON.stringify: splice text. The queue JSON does (indent 1).
One commit per step. "aged N" = current 0-based step index in cloud-j6-aged-sv.

Found while reading, fix with step 7: `fillStep` (tools/harness/walk-target.ts:167) does not fill `farFrom`, so
`{{lotX}}` stays text, farFail reads NaN and aged 41 is always HOLLOW. Add `cameraFarFrom` to its key list
(the mutant comment at :164 already names it) and test it.

1. Fire. AddFire works on an out lot (IL calls, assemblies-ea169: LotLocation, active Sim home lot, FireManager,
   CreateObject, RegisterFire; no lot-object read; tile burn chance on an out lot is inferred). Delete aged 82-90 and
   the fires-out logRequire. New job cloud-j6-fire-sv: aged 0-5, 17-31, 33-35, 39-43, pause, start_fire {{lotX}},{{lotZ}}
   (not soft, hollow), set_speed normal, recloud-in, wait 30. No clock jumps (the fire could burn out).
   logRequire `clouded-catchup: lot=0x[0-9A-F]{16} mechanisms=.* fires-out=[1-9]`.
2. Before aged 67/68: clouded-spawner-sv step 11 (recloud-kind:venue); its step 15 (recloud-in) before aged 72.
   Same recloud-kind step after aged 43 (aged 56 pages it in). Drop the TriggerSpawn logRequire; final log_match, hollow.
3. Party: own job cloud-j6-party-sv (remove aged 65-66 and its logRequire). Play loads all NPC homes and the host is
   random (CloudedSpawnerSweep.cs:222). Proposal, unverified: soft step reflect_call CloudedBornCheck recloud-npc,
   until = same call matches `no loaded NPC home`, everyS 5, maxS 600; then party (hard, hollow) and log_match
   `npc party home .* paged=1` with hollow.
4. J6b: delete steps 20-25; require `cloudedborn: ce-catchup lot=0x[0-9A-F]{16} spawners=[1-9][0-9]* changed=1`
   (queue logRequire + regexCases, repro regexCases; drop the unused meteor regex case and kCloudedMeteorSkip text).
5. aged 37 (fishtankdirt) hard + hollow; wildflower hard, `wildflower (ok|FAIL) lot=0x`, hollow; pagein-due, J6b 17,
   aged 16: hollow. Copy `stepFailText` + its asserts from C:\ts3wt\release-matrix-alarmfix-1231 41ed46bb72
   (fixes-require.ts:179-181, :434-436, and repro.ts call site), condition also `start_fire`.
6. Delete aged 61 and the coops logRequire (aged 58 already needs ChickenCoopClassic). Note: coop-eggs=n was the only
   evidence specific to kCloudedCatchUpCoopEggs (CloudedCatchUpCoop.cs:47); check what AddEggs:n proves with it off.
   slices: `(?:clouded-catchup: lot=0x[0-9A-F]{16} mechanisms=|ts3fixes: \+ )[^\n]*slices=[1-9]` (pieces: CloudedCore.cs:2727).
7. farFrom -> cameraFarFrom: walk-target.ts:144,164,167; repro.ts:351; repro-loop.ts:278 (STEP_KEYS); aged 41.
8. timeoutMin 60 on all jobs; "stress" in the notes.
9. regexCases, test-audit.ts --at write, repro-wiring-selftest.ts --self-check, repro-order-check, fixes-require,
   queue.ts self-check, dry-run (background, timeout 600).
