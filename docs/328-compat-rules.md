# 328. Compatibility rules: when an overlap actually breaks something

Date: 2026-11-22. Status: **static** (rules written, scan layer built, applied to both matrices; the in-game proof queue `compat-rules-proof-1122` is written, queued behind the 11-22 chains, **not run yet**; §7 resolution: runtime precedence for 3 fixes on 13 mod methods built, default on, in the same queue). Step 1 of the three-step plan Rodney approved on 2026-11-22: (1) one rule per overlap kind, (2) prove the rules in game on a few sample mods, (3) put them into `compat-scan.ts` and offer them to Apex's ModConflicts. The step-3 code here is only the rule layer in `compat-scan.ts` (a new `rule` column, on by default). The `verdict` column is unchanged.

Data: [`docs/data/compat-rules.json`](data/compat-rules.json) (every rule: id, kind, condition, outcome, player wording, evidence level, counter-examples). Code: `tools/compat-scan.ts` (`findingRule`, `rowRule`, `pairRule`, `moduleFacts`, `keyFinding`, `tuningOverlap`, `findingsFromEvidence`). Self-test: `node tools/compat-scan.ts --self-check` runs a fixture for every rule in the JSON file (no EA or mod content) and the regex cases.

## 1. The question

The scan's `overlap` verdict says that a mod and one of our features reach the same game code. It does not say whether anything breaks. A rule turns each finding into one of four outcomes:

- **compatible**: nothing in the way, for the stated reason.
- **caveat**: both work, with a limit the wording names (usually: our fix does not reach one of the mod's own actions).
- **incompatible**: something breaks or one side is lost.
- **not decided**: the scan lacks the fact the rule needs (rescan, or a game test).

A row's `rule` column is the worst outcome over its findings, then the rule ids with counts, worst first, for example `caveat: override-no-base x3, derives x199, override-calls-base x16, off-by-default x8`. `own issues` is added when the known-bad list names the mod. It is a separate flag: it says the mod has a problem of its own, with or without ours, and never changes the outcome.

## 2. Rules

Evidence: **static** = read from the files; **in-game proven** = a game run with the mod exists; **community-reported** = known from players and authors. Full condition, wording and counter-examples are in the JSON file.

| id | kind | condition (mechanical) | outcome | evidence |
|---|---|---|---|---|
| `no-overlap` | none | no finding | compatible | static |
| `derives` | derives | mod type subclasses a patched type, no override, no hiding copy | compatible | static |
| `derives-hides` | derives | patched method not virtual; the mod type declares a same-named non-override with the params of a game overload | caveat | static |
| `override-calls-base` | overrides | the override's IL has a `call` to the same name on a type in its base chain | compatible | static |
| `override-no-base` | overrides | the override's IL has no such call | caveat | static |
| `override-unread` | overrides | base-call fact missing (IL did not decode, or older evidence text) | not decided | static |
| `module-current` | replaces | the mod's copy of the module has every game type::method (compiler-generated names left out) and the patched method's IL shape equals the game's | compatible | static |
| `module-changed` | replaces | current as above, the patched method's IL shape differs | caveat | static |
| `module-old` | replaces | the copy lacks at least one game type::method: built for an older patch; wins over our switch defaults | incompatible | static |
| `module-unread` | replaces | module facts missing | not decided | static |
| `named` | named | ts3fixes looks the mod's type up by name (hook or stand-down) | compatible | in-game proven |
| `key-same` | key | same key, same bytes (RefPack-decompressed) | compatible | static |
| `key-different` | key | same key, different bytes, not script, not tuning | caveat | static |
| `key-script` | key | same key, different bytes, S3SA | incompatible | static |
| `tuning-disjoint` | key | _XML / ITUN, different bytes, no field changed by both | caveat | static |
| `tuning-overlap` | key | _XML / ITUN, a field set to different values by both | incompatible | static |
| `key-unread` | key | content not compared | not decided | static |
| `asi-standdown` | asi | shared hook address, one side stands down or chains | compatible | static |
| `asi-unguarded` | asi | shared hook address, no stand-down; wins over our switch defaults | incompatible | static |
| `off-by-default` | off-by-default | the finding's feature is off with the release defaults | compatible | static |
| `unknown` | unknown | verdict unknown (unreadable archive, unknown ASI) | not decided | static |
| `pair-core-same-module` | pair | two mods carry the same game module, both current | incompatible | community-reported |
| `pair-core-other-module` | pair | two core mods, different modules, both current | compatible | static |
| `pair-assembly-copies` | pair | one assembly name, different builds | incompatible | static |
| `pair-identical` | pair | byte-identical copies | compatible | static |
| `pair-interaction` | pair | two builds store the same game interaction Singleton | caveat | static |
| `pair-hook-conflict` | pair | two ASIs share an address, not coordinated | incompatible | static |
| `pair-area-hint` | pair | Apex WARNING (same area, write calls / listeners) | not decided | static |
| `own-issues` | own | known-bad list: known-bad, hang-seen or audit-confirmed | flag | in-game proven (hang-seen) / static (audit) |

### How the facts are read

- **Base call** (`override-*`): the IL of the mod's override is decoded and every `call` (not `callvirt`) target is resolved. A target with the same method name on any type in the mod type's base chain counts, so `base.Cleanup()` into the mod's own intermediate class counts too (that class is assumed to reach the game's). Spot-checked: More Romantic Interactions' cuddle interactions call `InteractionInstance::Cleanup` or their mod base's `Cleanup`, one does not; Buy Takeout's `FoodDeliverySituation.OnServiceStarting` makes 5 calls, none to the base.
- **Module build** (`module-*`): every replaced module's assembly version is `1.0.0.0` in every patch, so it cannot tell. The rule compares member sets instead: the 2009 builds of 343068 and 354513 lack about 7,300 of the 11,087 `Sims3GameplaySystems` types of Steam 1.67, the old 2x Weight and Fitness builds lack about 600-3,600, and every current build (simler90 UPDATE242, xCAS 1.67 / 1.69.43, 2x Weight 1.66 / 1.67 / 1.69) lacks none. The EA app 1.69 script assemblies are not in `game-copy`; the 1.69 builds of xCAS and 2x Weight match the Steam 1.67 member set, so the two editions are assumed to share it (inferred).
- **Changed** (`module-changed`): the IL shape (`managed-callgraph.ts` `ilShape`, compiler-generated names folded as in `tools/mod-method-diff.ts`) of each patched method, all overloads, in the mod's copy against the game's. The text says `changed by the mod` per method.
- **Hiding copy** (`derives-hides`): only for a non-virtual patched method. A `new` copy of a virtual patched method is no hiding here: the game's virtual calls still reach the patched base (Drinks for your Sims' `SingShowerSong.Cleanup` is such a copy, so Drinks stays `derives`).
- **Keys and tuning**: the bytes of both resources; tuning XML is split into leaf fields (`tag[i]/tag[j]@attr`, `.../#text`). With the game's version at hand each side's changes are compared, else any field both sides set to different values counts as overlap (shortcut, noted in the code).
- **Older rows**: a matrix row the current scan did not read (the 2026-11-02 player folder) gets its rule from its evidence text. The text has no base-call or module facts, so those rows get the `*-unread` rules.

## 3. Applied to both matrices

Every file under `game-copy/compat-mods` and the test install was rescanned with the rule layer (2026-11-22, 1 min 10 s, v0.3.1 release defaults, master's sources). The other 108 rows (the player folder of issue #165) took their rule from their evidence text. No rescanned row changed its `verdict`.

| matrix | rows | compatible | caveat | incompatible | not decided | own issues (flag) |
|---|---|---|---|---|---|---|
| master `docs/data/compat-matrix.csv` | 717 | 659 | 8 | 38 | 12 | 8 |
| `feature/compat-top500-1122` (MTS ranks 1-500 so far) | 978 | 904 | 20 | 42 | 12 | 10 |

What the old verdict becomes:

| old verdict | master | top500 branch |
|---|---|---|
| no overlap | 612 compatible | 819 compatible |
| overlap | 104: 47 compatible, 8 caveat, 38 incompatible, 11 not decided | 158: 85 compatible, 20 caveat, 42 incompatible, 11 not decided |
| unknown | 1 not decided | 1 not decided |

### Rows where the rule changes what "overlap" meant

- **2x Weight and Fitness (470349), 47 files, all "overlap, same code, not tested together":** 38 builds for patch 1.63 and older (and the three unnumbered ones) are **incompatible** (`module-old`). The 9 builds for 1.66, 1.67 and 1.69 (all editions) are **compatible** with ours (`module-current`). Next to the test install's simler90 core they are still `pair-core-same-module` (one core mod per module).
- **Debug Console Command Enabler (343068), No Shoo Mod (354513), 4 files (top500 branch only):** **incompatible** (`module-old`), as planned.
- **xCAS (434270), 4 files:** **compatible** (`module-current`): the scan now agrees with the hand-made IL diff.
- **Buy Takeout (413311):** was HARMLESS by code read; now **caveat**. Its `FoodDeliverySituation.OnServiceStarting` overrides `ServiceSituation.OnServiceStarting` without calling it, so our `serviceshowalarm` fix skips its delivery visit.
- **More Romantic Interactions v2 (691427):** was in the HARMLESS interaction list; now **caveat**: one of its interactions overrides `InteractionInstance.Cleanup` without a base call. It also has own issues (audit-confirmed script error).
- **Sims 3 Store Updates 021-040 and 041-051 (test install):** now **caveat** (`Cleanup` without base call). Store Fixes and Updates 001-020 are compatible.
- **simler90 core (659969) and NRaas ErrorTrap (test install):** **caveat** (`module-changed`). simler90 changes 25 of the patched `Sims3GameplaySystems` methods (docs/318 named one: the lot and inventory cleanup), for example `StoryProgressionService::TryOneAction`, `Household::Add`, `PetPool::RandomRemovePet`. ErrorTrap's own `ScriptCore` changes `ScriptProxy::OnScriptError`. Our fix wraps their version of those steps. Both are in every game test.
- **Moar Interactions (437344):** **caveat** (`override-no-base x3`: the two visit `Run` overrides and `OnServiceStarting`), as the matrix note said.
- **Top500 branch, new caveats:** Chef's Plant (495651, `HarvestPlant.UpdateGardeningSkillJournal`), Bistro set (513025, `Cleanup`), University shells (611709, `VisitCommunityLot.Run`), Enhanced Vampires (648599, `Cleanup`), Toddler Independence (655350, `StairsPortalComponent.OnPortalStart`), Enhanced Hospitals (666384, `Pregnancy.HaveTheBaby`): an override without a base call. Pool Jobs for Lifeguards (574660): `derives-hides` (its `SurveyBeach` hides `SurveyLot`), the bypass docs/318 found by hand that the old scan called derives only.
- **47 / 85 overlap rows become compatible:** the interaction mods whose overrides all call the base (Housecleaning, Scribbling Pad, Death Note, Study Skills Online, Gardener Service, the TSS toddler and baby mods and more), NRaas Overwatch, MasterController and Register (`named`), xCAS and the current 2x Weight builds.
- **11 overlap rows become not decided:** all in the 2026-11-02 player folder (Library_10/14/15/16 and others, its copy of Moar Interactions, `simler90+fixes`, Tiny UI Fix). Their evidence text predates the base-call and module checks, and we have no copy to rescan.
- **Own issues (flag):** Enhanced Witches and Add Any Lot Size (hang-seen), and the audit-confirmed crash and hang builds: Builder Stuff's Make NPC Door Fix and Build/Buy Restriction Choker, Drinks 1.63, More Romantic Interactions v2, Dexter the Bear, Weapons System, plus Enhanced Vampires and Pool Jobs for Lifeguards on the top500 branch. New `known-bad-mods.json` status `audit-confirmed`, matched by the audited build's file name only.

Not in the data: no row shares a resource key with `ts3fixes.package` (2 keys), no row has only off-by-default features, and no ASI other than S3MM is known by name. Those rules rest on fixtures alone.

## 4. Mod-vs-mod (Apex ModConflicts)

The same rules decide Apex's pair reports (`pairRule`, and `keyFinding` + `findingRule` for keys):

| Apex level and kind | our rule |
|---|---|
| CONFLICT resource key | `key-same` (Apex would not report), `key-different`, `key-script`, `tuning-disjoint`, `tuning-overlap` |
| CONFLICT core mod | `pair-core-same-module` (incompatible) or `pair-core-other-module` (compatible); an old build is `module-old` |
| CONFLICT assembly | `pair-assembly-copies` |
| CONFLICT interaction | `pair-interaction` (caveat: one version of that action is lost) |
| CONFLICT native hook | `pair-hook-conflict`; coordinated overlaps (INFO) are `asi-standdown` |
| WARNING | `pair-area-hint` (not decided) |
| INFO identical copies | `pair-identical` |

Step 3 (later): the JSON rule file and these mappings go to Apex as a PR against `installer/ApexSetup.Core/ModConflicts.json` / `ModConflicts.cs`, after step 2.

## 5. Step 2: proof queue (queued 2026-11-22, waiter `probe-out/compat-wait-1122.sh`, after the sp-instantiate-guard chain)

`tools/harness/queues/compat-rules-proof-1122.json`, 14 jobs, about 4 h; it also runs the `compat-overlap-1122` set, so it replaces that queue. Master set m1122 (0.36.299-m1122), release defaults; group R on `ts3fixes.package.compat-resolve-1122`, Apex + bridge, Baseline-IP. Sets: `docs/data/compat-rules-*-1122.json` (`tools/mod-set.ts build` first).

| group | rules | sample mods | PASS |
|---|---|---|---|
| A | override-calls-base, derives (compatible) | Housecleaning For All (411634), Scribbling Pad (422974), Death Note (498188) | smoke: assemblies in the script line, version read back; 10 min ON: 0 script errors, no crash or hang; judged against the OFF control |
| B | override-no-base, derives-hides (caveat) | Buy Takeout (413311), Moar Interactions (437344), Pool Jobs for Lifeguards (574660) | as A, assemblies in the script line; the mods' own actions keep working |
| C | module-current, module-changed, pair-core-other-module | xCAS full Steam 1.67 (434270) with the test install's simler90 core | as A |
| overlap set | the 21 overlap mods of compat-overlap-1122 | docs/data/compat-overlap-1122.json | as A; PASS moves them to "in our test setup" |
| R | runtime precedence (§7.3) | Pool Jobs for Lifeguards (574660), Toddler Independence (655350), Bistro Set (513025); Store Updates repacks in the test install | 7 `compat precedence: ... ok` lines, none refused, 0 script errors, no crash or hang |
| E | own-issues | Builder Stuff Make NPC Door Fix (450059), OFF only | a REPORT line: its world-load script error shows with none of our mods |
| D | module-old (incompatible) | Debug Enabler 1.2.7 (343068), No Shoo base game (354513), 2x Weight patch 1.50 build (470349), each alone, OFF only | expected FAIL with our mods OFF (load error, script errors or hang), judged by hand; INCONCLUSIVE if it plays clean |

Groups without a game job: `named` (NRaas Overwatch and ErrorTrap are in every run), `asi-*` (we never install S3MM), `key-*` / `tuning-*` / `off-by-default` (no row in our data).

Open point for group D: the test install's simler90 core also replaces `Sims3GameplaySystems`. If its copy wins, the old build never loads. The queue has no key to take one test-install file out for a job, so an INCONCLUSIVE D row is rerun with simler90 moved out by hand.

## 6. Gaps

- Static only until the queue runs. `in-game proven` is claimed only for `named` (the test install) and the hang-seen part of `own-issues`.
- Base call: one level. An override that calls base only on some paths counts as calling it; an intermediate mod class is assumed to reach the game's method.
- Module build is judged against Steam 1.67's assemblies; the EA 1.69 member set is inferred to be the same (§2).
- Tuning disjointness without the game's base version treats a field that only one side has as that side's own.
- The pair rules have no scanner here; Apex finds the pairs.
- `docs/COMPATIBILITY.md` and the matrix CSV are not changed on this branch (branch `feature/compat-top500-1122` is still adding rows): the next matrix write (`--matrix`) adds the `rule` column, and the page's column table then needs a `rule` line.

## 7. Resolution: their fix or ours (2026-11-22, branch `feature/compat-resolve-1122`)

Rodney (2026-11-22): where a mod conflicts, use their fix when it is better than ours, make ours win when ours is better, and send per-mod setting fixes to Apex's setup installer. Every caveat and incompatible row of both matrices was compared statically: what the mod's method does (member tokens of its IL: calls, fields, strings, read locally, nothing copied) against what our fix does at the same place, then correctness, crash / hang / save safety, cost, the household rule and the audit evidence (docs/318, `known-bad-mods.json`).

Verdicts: **OURS-BETTER** = our fix is missing for the mod's interactions and can sit around the mod's own code at run time; **THEIRS-BETTER** = the mod fixes the same EA bug better, so our feature would stand down; **EQUAL / COMPLEMENTARY** = no change: the mod has no copy of the bug we fix, or both fixes run side by side; **N/A (old build)** = the mod's copy of a game module is for an older patch: no fix comparison, the player needs the mod's current build.

### 7.1 Counts

| matrix | rows | OURS-BETTER | THEIRS-BETTER | EQUAL / COMPLEMENTARY | N/A (old build) |
|---|---|---|---|---|---|
| master | 46 (8 caveat, 38 incompatible) | 3 | 0 | 5 | 38 |
| top500 branch | 62 (20 caveat, 42 incompatible) | 9 | 0 | 11 | 42 |

### 7.2 Per row

| mod (MTS id) | rows m / t | rule | their method vs our fix | verdict | resolution |
|---|---|---|---|---|---|
| Sims 3 Store Updates 021-040, 041-051 (test install) | 2 / 2 | override-no-base | `WOBake`, `TGCook`, `JuggleEggTrick`, `OnionVolcano` `Cleanup` never call `InteractionInstance.Cleanup` and never touch `mVfxs` [verified, IL tokens]: EA's effect-list leak (cleanupvfx) stays for them | OURS-BETTER | runtime precedence (7.3) |
| More Romantic Interactions v2 (691427) | 1 / 1 | override-no-base | `ShowerTogetherX.Cleanup` exits its situation only, no base call, no `mVfxs` [verified, IL] | OURS-BETTER | runtime precedence |
| Bistro Set (513025), both builds | 0 / 2 | override-no-base | `OFBOven+DoWaiterIdles.Cleanup` is an empty body [verified, IL: 1 instruction] | OURS-BETTER | runtime precedence |
| Enhanced Vampires (648599) | 0 / 1 | override-no-base | 5 drink interactions' `Cleanup` destroy their jig only [verified, IL] | OURS-BETTER | runtime precedence |
| Pool Jobs for Lifeguards (574660) | 0 / 1 | derives-hides | its `SurveyBeach.SurveyLot` copy adds the exit reason when the job is gone and goes on into `RescueCheck` [verified, IL; audit-confirmed crash, docs/318]: EA's bug, which lifeguardquit fixes for the game's class | OURS-BETTER | runtime precedence |
| Toddler Independence (655350), both builds | 0 / 2 | override-no-base | its `OnPortalStart` copy (625 instructions vs EA's 326) waits on EA's `ActiveUserEntry.mbSleeping` in its **own** `mSleepingTasks` and adds an exit when the interaction is cancelled [verified, IL]; no deadline, so an NPC stuck on a stair waits for ever (stairwaitend). Their cancel exit stays | OURS-BETTER (deadline) + theirs kept (cancel) | runtime precedence |
| Buy Takeout (413311) | 1 / 1 | override-no-base | `FoodDeliverySituation.OnServiceStarting` shows the Sim at once (`MakeServiceSimVisible`), sets no show alarm [verified, IL]: the alarm re-arm our serviceshowalarm fixes does not exist there | EQUAL / COMPLEMENTARY | none. Open, inferred: a route retry calls their method again, so the Sim is made visible once per retry (EA's over-decrement in another form); not built |
| Moar Interactions (437344) | 1 / 1 | override-no-base | `UpgradeSituation.OnServiceStarting`: as Buy Takeout. `VisitLotWith` / `VisitCommunityLotWith.Run` are the mod's own visits (player-directed, household Sims, which visitonlot / visit shortcuts leave alone anyway) [inferred from the interaction names] | EQUAL / COMPLEMENTARY | none |
| University More Shell Entries (611709) | 0 / 1 | override-no-base | `VisitCommunityLotLabLecture` / `...NpcFollower.Run` are the mod's feature (docs/202 §3.6.4: every community visit in an install with it) | EQUAL / COMPLEMENTARY | none; our placement shortcut already reaches its Run through `unseenfbtrip` (`VclSubHook*`, off by default) |
| Chef's Plant (495651), 4 builds | 0 / 4 | override-no-base | `ChefPlant.UpdateGardeningSkillJournal` only logs harvests, no mushroom / collecting step [verified, IL]: the selected-Sim credit bug harvestextras fixes is mushroom-only | EQUAL / COMPLEMENTARY | none (the skipped fix has nothing to fix there) |
| Enhanced Hospitals (666384) | 0 / 1 | override-no-base | donor / surrogate `HaveTheBaby` runs its own hospital flow [verified, IL] | EQUAL / COMPLEMENTARY | none; birthroute's route protection (F6) keys on the interaction priority, not on this method [inferred: their priority level not read] |
| simler90 core (659969), compat-mods + test install | 2 / 2 | module-changed | 25 patched methods changed, nearly all by added calls (`simler90Extras.*`, null / household checks) [verified, IL diff]. Every one of our 25 hooks (6 more are off by default) calls the original on its normal path, so their version runs inside ours. Already integrated: sprecheck calls their story notification, the venue cleanup spread calls their four extras, petpoolorphan was built over their pet disposal. Same bug fixed twice, both harmless together: vampire hunt glow, Perform For Tips end for NPCs, uncle-check null guards. One gap: visitonlot's townie arrival (`Arrive()`) skips their `VisitCommunityLot.Run` and its added household check (unseen townies only) | EQUAL / COMPLEMENTARY | none |
| NRaas ErrorTrap (test install) | 1 / 1 | module-changed | its `ScriptCore` changes `ScriptProxy.OnScriptError`; our errortraploop hook was built for that version and wraps it | EQUAL / COMPLEMENTARY | none |
| 2x Weight and Fitness, old builds (470349) | 38 / 38 | module-old | a full `Sims3GameplaySystems` for patch 1.63 or older | N/A (old build) | installer notice: use the 1.66 / 1.67 / 1.69 build |
| Debug Enabler 1.2.7 (343068), No Shoo (354513) | 0 / 4 | module-old | 2009 `Sims3GameplaySystems` copies | N/A (old build) | installer notice: remove |

THEIRS-BETTER: none found. The closest cases are simler90's duplicates of three of our fixes; both run and neither undoes the other, so a stand-down would only save microseconds. **Stand-down list: unchanged** (S3MM, docs/291; the envlistmemoexact conflict list stays empty).

### 7.3 Runtime precedence (built, default on)

`mods/ts3fixes/src/CompatResolve.cs` + `CompatResolveCore.cs` (table), build `ts3fixes.package.compat-resolve-1122` (master m1122 sources + this). At tuning time and at every world load, for each loaded mod assembly in the table, our hook goes onto the mod's own method with `Patch` (the mod's files are never touched). Each hook calls the fix's shared step and is pass-through while that fix's switch is off; no new switch, no new counter slots (the fix's counters count these too). One line per target goes to `ts3native.log` at world load: `ts3fixes: compat precedence: <fix> on <type>.<method> (<assembly> <mvid8>): ok`, or why it was left alone.

| fix | hook on | targets |
|---|---|---|
| cleanupvfx | after the mod's `Cleanup`: a live game disposes `mVfxs`, then nulls it (a build that does call the base finds null) | 11: Store 021-040 `WOBake`; Store 041-051 `TGCook`, `JuggleEggTrick`, `OnionVolcano`; MRI v2 `ShowerTogetherX`; Bistro `DoWaiterIdles`; Enhanced Vampires `CompelToDrink`, `AskForPermissionToDrink`, `CompelToDrinkAuto`, `CompelToDrinkMaster`, `CommandToDrink` |
| lifeguardquit | before the mod's `SurveyBeach.SurveyLot` copy: the mod's own test (no occupation or no job) ends the loop, as EA's fix does | Pool Jobs for Lifeguards |
| stairwaitend | around the mod's `OnPortalStart` copy: the 30 sim-minute deadline on the entry in the copy's own `mSleepingTasks` (`SweTasksOf` reads the subclass field); household, selected and unknown-scope Sims keep the wait | Toddler Independence (both builds) |

Household rule: cleanupvfx and lifeguardquit are EA bug fixes exact for every Sim (as on the game's methods); stairwaitend keeps its `HouseholdExempt` test. Existing hook bodies are unchanged (saved task frames, docs/242 / 293); the stair hook's deadline step moved into shared helpers used only by the new hooks. Self-check: `node tools/selftest/compatresolve/run.ts` (table slots, loaded match, survey stop test, log line). In-game check: queue `compat-rules-proof-1122` job `ip-rules-r-resolve-on` (Pool Jobs, Toddler Independence, Bistro Set; the Store repacks are in the test install): PASS = 7 `ok` lines, none refused, 0 script errors, no crash or hang. Evidence level until then: static.

### 7.4 Installer settings (for Apex's setup installer)

`docs/data/compat-installer-settings.json`. No verified per-mod setting turns off a conflicting part, so `settings` is empty; the three `module-old` mods get player notices (no setting can fix an old module; the installer must not change mod files). `candidatesChecked` lists the rows where a setting was looked for. PR body draft for Apex: not opened (Rodney first).
