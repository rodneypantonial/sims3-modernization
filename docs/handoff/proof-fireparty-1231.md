# proof-fireparty-1231: clouding on-proof for party and meteor

Queue `tools/harness/queues/proof-fireparty-1231-ea.json` (WRITTEN, NOT RUN, about 35 min, estimate). Package `ts3fixes.package.fireparty1231-ea169` (sha256 12a60adb13eb..., copied to game-copy; native and agent pins stay clfinal1231d).

| Switch | Trigger | Proof |
|---|---|---|
| kCloudedNpcParty | loaded NPC homes re-clouded, then EA's bonfire party | `npc party home ... paged=1` (CloudedSpawnerSweep.cs, SwPartyPage) + `party-state ok ... born-homes 0` (new test-only check); paged=0 or born home = FAIL, no party or unborn host = HOLLOW |
| kCloudedMeteorSkip | existing repro `clouded-spawner-ol` (meteor op) | `meteor draw loaded-only lot=0x...` (CloudedSpawnerSweep.cs, MeteorHook) + roundtrip differs 0. Rocks stay; not checked |

## kCloudedCatchUpFireDamp: feasible by source, job NOT built (context cap)
- [V] IL, EA 1.69 Sims3GameplaySystems: `Fire` is a GameObject whose `OnLoad` restarts its full-fire effect, so a fire is meant to survive a save. `FireManager` is persistable. Not proven in game, and no burn-out or save refusal check was read [I].
- [V] `start_fire` takes object, sim or x,z (StoryHandlers.cs:571) and calls `FireManager.AddFire(pos, true)`; it needs an active Sim with a home lot.
- [V] No existing op gives a far lot's position or says whether one lot is in the save list. `catchuppick` (CloudedCatchUp.cs:548) only picks lots with plants; `saveload-roundtrip` prints counts only. So the job needs two test-only ops and a new ts3fixes build.
- To build: (1) op `firepick`: from `sCbMarkClasses`, a loaded lot with no household, vacant or tagged venue, no Sim on it, not `CxRefused`, far from camera and household Sims; `AddFire` at its centre; set `sCxPick`; print lot id or none. (2) op `firelisted`: is `sCxPick` in the list the last save wrote (CloudedSaveLoad.cs:601-625).
- Repro (model `clouded-catchup-sv`): move camera far, set_speed paused, firepick (hollow), `catchupstate` `fires=[1-9]` (hollow), save with Clouded.SaveLoad=1 in the queue ini, firelisted (hollow), `catchupstate` `fires=[1-9]` (hollow), reload, `catchupstate` `born=True` (hollow), `catchuppage` `born=True`, then log_match `fires-out=[1-9]` for that lot and `catchupstate` `fires=0 .*born=False` (no hollow on the last two). `fires=` on the catch-up line counts alarms fired, not burning fires: use the state line for fires=0.

## Unverified
- Build refs came from game-copy/assemblies; edition match with EA 1.69 not confirmed (the build's ref check reported 0 missing).
- Party: EA picks the host at random, so HOLLOW is possible. Guests are not checked. A party that pages in through another path than SwPartyPage reads HOLLOW.
- Audit fix 12-31: party sends 10 recloud-npc pairs (poll ends on out or refusal, maxS 60, ignored on failure), waits 5 s, checks the paged=1 line last; meteor checks a lot is out while paused and reads missing cause-effect data as HOLLOW (extra log_match step). The party-start hollow text also covers a thrown exception; read the step answer on HOLLOW.
- Meteor: `clouded-spawner-ol` FAILs its meteor step if EA takes the household branch (no draw).
- 12-31 later: clouded-spawner-ol waits now have progress guards and the dialog window is 900 s, re-armed before trip 1, new game 2 and trip 2; party throw no longer reads HOLLOW. test-audit write/start and queue dry run exit 0.
- No game run, gate, selftest-all or push.

## Fire damp, 12-31 second pass (stopped at context cap; WIP)
Done, NOT COMPILED: ops `firepick` / `firelisted` (CloudedCatchUp.cs CxFireCheck, routed in CloudedBorn.cs CloudedBornCheck). firelisted needs `sCslListed` (CloudedSaveLoad.cs CslStage): an in-memory set filled at every save stage, so this small part also runs when not called; nothing reads it in play.

Gap answers (IL, game-copy/il-ea169/Sims3GameplaySystems.il):
- Burn-out [V]: Fire.StartAsFlames arms "Fire Lifetime Alarm" at kFireLifetime 180 min, repeating every 5 min (cctor about :2391587); TestGoingOut is a random chance. OnCreation arms only the 15 min smolder alarm (about :2388553). Paused game: nothing runs, so pause before firepick. Alarms of a lot that is out not running until page-in [I].
- Save refusal [V]: InWorldState.CanSaveGame checks save state, sub-state switching and QuitDisabled, no fire. CslStage has no fire condition (its holds are the dive well / cave warp only). RcWouldRefuse refuses a lot on fire ("lot on fire", CloudedRecloud.cs:1130): re-cloud only, not the save list. So the job is possible.
- New: CxRun returns before the damp when dt <= 0 (CloudedCatchUp.cs:191). Run normal speed about 20 s after the reload before `catchuppage`.

Left to do:
1. Package build (lineage fireparty-ea169), register, the selftest covering the test ops.
2. Repro `clouded-firedamp-sv` (model `clouded-saveload-catchup-sv`), queue proof-firedamp-1231-ea.json (Clouded.SaveLoad=1), fix-repro-check, test-audit write/start, dry run. Steps (H = hollow): accept Mod Scripts; dialog_expect 900; load_world Sunset Valley; picker_play; set_speed pause; `status` marks [1-9] (H); camera target {100,0,100}; `firepick` `^clouded-catchup: firepick lot=0x[0-9A-F]{16}` (H); `catchupstate` `fires=[1-9]` (H); dialog_expect 900; save_game; `firelisted` `listed=True` (H); `catchupstate` `fires=[1-9]` (H); main_menu; load_save; pause; `catchupstate` `born=True` (H); normal 20 s; pause; `catchuppage` `born=True` (H); normal 20 s; pause; log_match mustMatch `^log_match: clouded-catchup: lot=0x[0-9A-F]{16} .*fires-out=[1-9].*pick=1` (no H; `pick=1` anchors the lot); `catchupstate` `fires=0 .*born=False` (no H).
3. Not done either: re-audit fixes for the party and meteor jobs (1-based steps at eb6d72de46). cloud-fp-party-br: delete "soft" from steps 26, 27; step 21 maxS 60 to 90; dialog_expect 900 after step 6. clouded-spawner-ol: after step 30 copy party step 29 (`recloud-in`, waitS 5; fill skips lots that are out, CloudedBorn.cs:3058-3060, else step 31 stalls); correct step 30 note; step 1 progress.maxS 150 to 300. Then fix-repro-check, test-audit write/start, dry run.
