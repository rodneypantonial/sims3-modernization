# lostsim-recreate-1222: when the repair of a broken Sim fails, recreate it on its own record

Design only, 2026-12-22, no code changed. Branch `bugfix/lostsim-recreate-1222` from cdef412271. Background: `docs/handoff/lostsim-repair-1222.md`, Agent 6 to 9. Rodney 2026-12-22: if the repair fails, recreate the Sim with the same details; the player should not notice. A broken Sim is never simply removed.

[V] = read in EA's decompiled code or ours. [I] = inferred, check before building. EA files: `SimDescription.cs`, `Sim.cs`, `GameObject.cs`, `GlobalFunctions.cs`, `ScriptProxy.cs`, SimIFace `Simulator.cs`.

## Verdict
**Option (a): keep the SimDescription object and its ID, replace only the part that stops the build, build again.** The body is made fresh every time anyway, so "retire the old record" is never needed. New next to `DsRepair`: a part of the record may be exchanged, one at a time, each with undo.

## 1. Why a repair can fail
How a failure shows:
- `GameObject.Init` runs `OnCreation`, `PlaceObjectOnLot`, `OnStartup` with no catch [V]. `ScriptProxy.SetLogic` catches only `ResetException` [V]. A script Init that throws ends as an engine create failure, and `GlobalFunctions.CreateFromKeyAndData` then makes a FailureObject [V, native half from docs/200]. `Instantiate` casts it to Sim and gets null [V]. So the cause is probably **not** in our "make threw" log line, and a throwing `OnCreation` does fail the build (open point (d) of Agent 2) [I until seen live].
- Each such try probably leaves a FailureObject at the spot [I]. The recreate step must find and destroy it, or the save carries it.
- After the body is made, `Instantiate` still runs the Homework skill, `OccultManager.SetupForInstantiatedSim`, cause and effect, `HealthManager.Startup` and roommates, without a catch [V]. A throw there leaves a linked, valid, half set up body. `DsHasSim` tests only link and object [V], so **today's repair and normal make can accept a half-built Sim**. The completeness test in section 4 closes that for both.

| Cause | Evidence | Fails again on the same record? | Safe default |
|---|---|---|---|
| Link to a dead body | `Instantiate` returns `CreatedSim` when set [V] | no, repaired today | none |
| No valid visible outfit | `Sim.OnStartup` unlinks and destroys [V] | yes, if no outfit is valid (the repair tries the others) | new Everyday outfit |
| Outfit table null or throws | `GetOutfit`, `GetOutfitCount` [I] | yes | same |
| Home, lot or spot missing, lot clouded | `DsMake`, `DsRepair` [V] | yes, until a loaded lot is used | active home's lot corners; household and home link stay |
| Household null | `Sim.OnCreation` reads `Household.SimDescriptions` unchecked [V] | yes | none: refuse |
| Career or school | `OnCreation` calls `CareerManager.OnLoadFixup`, `AssignSchool` [V]; `Career.OnLoadFixup` indexes the level table unchecked [V] | yes | set aside for the build, put back after; replace only a job that still throws |
| One skill, trait or travel buff | loops in `OnCreation` without a catch [V] | yes | take out only the entry that throws |
| Record part null (skills, occult, celebrity, life events, pets, chips, visa, relic, tomb, singing) | `Fixup()` makes an empty one when null; `TraitManager` null is not covered [V] | yes | empty manager, as `Fixup` does; its content was already gone |
| Pregnancy | `Pregnancy.Continue` in `OnCreation` [V] | yes | set aside, put back; still throws: refuse, never end a pregnancy |
| Occult or age state | `SetupForInstantiatedSim`, `AgingState.PreInstantiateSim` [V] | yes | none: refuse |
| Engine fault, or object creation switched off | `sCreatingObjectsAllowed`, failed resource [V] | yes, for every Sim | none: refuse, exchange nothing |

Motives, moodlets, position and queue are made with each body (`OnCreation`) [V], so they are not a cause on the record.

Control before blaming the record: if every build of this save failed, the engine is at fault; stop.

Do not call `SimDescription.Fixup()` itself. In a town started from a world file it also resets lifetime happiness and home world, and it touches outfits and virtual lots [V]. Copy only its null rules.

## 2. Options
| | (a) same record | (b) new record, references moved | (c) EA's own export and import |
|---|---|---|---|
| ID | same | `Init` calls `MakeUniqueId` [V]: every ID holder must change | household import remaps IDs unless it is a travel import [V] |
| Carried by EA | everything stays | constructor from `SimDescriptionCore`: name, looks, traits, favourites, wish, supernatural data; `Init` makes **new empty** genealogy, skills, career, occult, celebrity, life events [V] | `ExportContent` covers most of the record but reads managers unchecked [V], so a broken part can break the export too |
| Not covered | nothing | relationships, partner, household, role, service, urn, alarms, listeners, mod data keyed by ID | relationships and role are not in the per-Sim export [V] |
| Two records at once | never | during the move | during the import |
| Retiring the old one | not needed | `Dispose` drops relationships, jobs, pregnancy, household, partner, role, service [V] | same |

(a) is confirmed as safest. In (b) and (c) a missed reference is a silent loss. EA's travel return also merges into an existing record (`MergeTravelInformation`, called in `GameStates.cs`) [V callers, body not read]. For wishes and moodlets EA has `DnPExportData` and `TravelBuffs`, but both are filled from the living old body, so they do not help here.

(b) could only matter when the record object itself is unreadable, and then its sources are unreadable too. Not designed.

## 3. What survives with (a)
| | Result |
|---|---|
| Name, age, life state, bio, favourites, lifetime wish and happiness | kept |
| Traits, skills, books read, opportunity history | kept; only a single entry that throws is taken out |
| Career and school | kept; replaced only when the job itself throws |
| Relationships, partner, genealogy, household membership | kept, same record and ID |
| Selected Sim | control must go to the new body: check `PlumbBob.SelectedActor` [I] |
| Memories, celebrity, visa, tomb and relic counts, health | kept |
| Occult data, robot chips, pet data | kept |
| Pregnancy | kept, `Continue` runs on the new body |
| Ghost, death type, urn | kept. The dead are not ours in `DsDecide`, so no urn ghost is rebuilt |
| Role | kept on the record |
| Service | EA's body dispose removes the Sim from all services [V]; already so when the body died, as in today's repair |
| Belongings | not on the record. What `UdKeepState` stashed comes back through the Instantiate hook (`UdRestore`, `sUdStash`) in the same session; after a load it stays in the family inventory [V]. Items on a body lost without our stash are gone before we start |
| Far record (time, career, timed moodlets) | returned by `sFt4.Drop`, `DsCareer`, FarBuff, as in the `SaveMake` success path |
| Active wishes, opportunity in progress | lived on the body, new ones are made for a selectable Sim [V: `SetupSelectableSimManagers`]: **lost** |
| Other moodlets, motives, current action, carried item, position | lived on the body: **lost**, start values |
| Outfits | kept; one is added only when none is valid |

The losses already apply to every repair by `DsRepair`. Recreate adds only a new outfit or one replaced part.

## 4. Order of steps
New `DsRecreate(d, at)`, right after `DsRepair` failed to build (not when it waits for the copy). **Every** Sim needs the copy here, never-played NPCs too, because this step may change the record.

0. Gate: switch on, `sHhbGame`, `CnSureNow()`, `sCn.CopyThere(...)`. No copy: add to `sRpWait` and touch nothing; `CnCopy` runs in this refused save, the recreate in the next. Travel and move saves: never.
1. Stop on an engine fault, a null household, or a working body (`NoBody`).
2. Keep references: outfit table, job, school, each manager, pregnancy, default outfit key, `CreatedSim`.
3. Read test: each part in its own try. Null or throwing = suspect. Order: outfit, null managers, job, school, one skill, one trait, buffs, pregnancy.
4. Put the default in for one suspect, then `DsBuild` at a safe spot on a loaded lot. With no suspect, set the parts aside one after another in that order.
5. Build failed: destroy the half-built body and this try's FailureObject, put the part back, `DsWait`, next suspect. Null managers stay filled until the final undo.
6. Build worked: **completeness test**: `DsHasSim`; body and record point at each other; inventory, routing, queue, autonomy, motives and buff manager not null; valid visible outfit; still in its household; `SimDescription.Find(id)` is this record. Any miss = step 5.
7. Put the original part back on the living Sim and read it again. It reads: keep it, nothing was lost. It throws: keep the default and log which part.
8. Completeness test again, `SetObjectToReset`, then the caller's success path (far record, stash, career, `sDsResume`).
9. The barrier writes only when `DsBeforeSave` returns no names; `DsWatchTick` runs right before the write as today.

Undo at every point from step 2 to 8: end the body, put the references back, `CreatedSim` null, in a `finally`, as `ClearNpcCore.Repair` does. If the undo throws: set a broken flag like `sCn.Broken`, so nothing is saved until a reload.

Zero or two records cannot happen: the one record never leaves its household and is never disposed. Hold a swapped part across `DsBuild` only. `DsBuild` can itself wait one tick after a failure [V], so other tasks may see the swapped part then [I]: the put-back must go inside its build callback for a failed try.

Outfit default: copy another valid category first (Naked, then career). Only when none is valid: build one from the record's own skin tone, hair colours, age, gender and species, with EA's `Genetics` outfit code. Face shape is then lost, because it lives in the outfit [I].

## 5. When recreation fails too
Default: record and links stay, parts put back, save refused; the text names the Sim and the copy.

Writing after a safety copy would **not** surely lose only that Sim:
- Healthy record without a body: the record stays in the file. EA does not make a resident on load (docs/51 I-631-13); our load pass (`DesimReturn.cs`) or a household switch may. Little else at risk.
- Damaged record: at load `PostLoadFixUp` calls `Fixup()` per member and on any throw **disposes the record** [V], which drops relationships, jobs, pregnancy, partner, family tree entry and household membership [V]. That removes the Sim, against Rodney's rule, and other Sims lose their link to it.
- That dispose has no guard of its own [V]. If it throws too, the loop ends and later households get no fixup [V for the loop]. Whether the load goes on is not known: the caller was not found. This could damage more than one Sim.

So keep refusing. The way out for the player: the safety copy, or quit without saving.

## 6. Size
| File | Change |
|---|---|
| `mods/ts3fixes/src/ClearNpcCore.cs` | `Recreate`: pure step order with callbacks, about 80 lines; one more `RepairText` ending |
| `mods/ts3fixes/src/DesimSave.cs` | `DsRecreate`, `DsComplete`, part list, FailureObject cleanup; call after `DsRepair` in `SaveMake`, `HhbSave`, `DsHouseholdSave`; about 170 lines. `DsRepair` must tell "waits", "failed" and "made" apart |
| `Instantiator.cs`, `Fixes.cs` | switch `recreatelostsim`, default OFF, needs `repairlostsim` |
| `tools/selftest/clearnpc` | cases below, mutant lines |
| Harness | test-only setting that breaks one part of one named Sim |

Private fields need reflection [I: check each setter]; a missing field = that part is not tried.

Effort [I]: about 1.5 to 2 h of agent work, one review, two live jobs of about 15 min.

Selftests can prove: order, undo after a throw at every step, no swap without the copy, the engine-fault stop, refusal of a half-built body, putting back, the broken flag. They cannot prove that EA's build accepts the defaults.

One live case, two arms, on an NPC and a household member: (1) every outfit invalid, (2) a job whose level read throws. Save 1 must be refused and copied, save 2 written. After a load compare by ID: name, age, traits, skills, job level, relationships, parents, household, item count; one record per ID; no FailureObject. A stub that only fails the first N builds proves the flow, not the defaults.

## Next steps
1. Settle the [I] items: FailureObject left behind, caller of `PostLoadFixUp`, setters, outfit cache.
2. Build the completeness test first: it is a gap in today's repair too.
3. Then `Recreate`, selftests, live case.

Not read: `Pregnancy.Continue`, `SetupForInstantiatedSim`, `ImportContent` line by line, EA 1.69 differences. No docs/51 rows added yet.

## Decisions for Rodney
- No outfit is valid: the Sim comes back with the same colours, age and gender but probably another face and other clothes. Accept with a message, or refuse the save? Proposal: accept, name the Sim, keep the copy.
- The job itself is unreadable: same career at the same level if that reads; else entry level or refuse? Proposal: refuse for household Sims.
