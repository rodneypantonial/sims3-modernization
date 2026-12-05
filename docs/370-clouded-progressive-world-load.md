# 370. Clouded progressive world load (Modernization core, Atlas extends)

2026-12-04, branch `feature/clouded-load-1204`. Design for all packages; package P1 (must-load census) built, NOT RUN.
Rodney 2026-12-04: load-time gains may rest on static evidence (no timing run); correctness tests still apply; the
feature lives in Modernization and Boundless Atlas only extends it. Same rule for every other Atlas speedup that
helps ordinary worlds (§5): one implementation in Modernization, Atlas calls it, nothing copied.

Goal: on an ordinary 2048 m world (Sunset Valley), the loading screen loads only the must-load lots. Every other lot is
born paged under a cloud and loads per tick after the loading screen, inside the clouded budget, with page decode on a
worker. Fog stages, the crossing gate and route-around (non-destination clouded lots unroutable for all Sims, household
Sims included; Rodney's one approved household change) apply.

## 1. Static load-time evidence (the accepted justification)

All numbers come from one profiling run (s3 docs/39 §10.1, 2026-10-19, i7-11800H, NVMe, warm cache) as broken down in
Atlas docs/033 §3 (table at lines 64-69) and Atlas docs/023.

| Sunset Valley load | Measured [verified, docs/39 §10.1, Atlas docs/033] |
|---|---|
| Harness load (close to loading-screen time) | 24 / 25 s |
| `LoadWorld` | 11.39 / 11.61 s |
| `LoadLots` (all lots: shell, renderer, objects created, bound, scene-added) | 9.85 / 10.08 s (85-88 % of `LoadWorld`) |
| Terrain init + `World_PostLoadInit` | ~0.36 s |
| Routing (water grid; lot quadtrees only 11-14 ms) | 0.99 s |
| Script side (`PostLoad` per object, `OnWorldLoadFinished` handlers) | 4.36 / 5.58 s |
| Managed setup before `LoadWorld` | 7.3-8.5 s |
| Lots / objects | 92 lots, 11,948 objects (95-136 per lot) [verified, Atlas docs/023] |

- Per-lot work: object instantiation ~0.85 ms per object, 85-120 ms per lot [verified as a division of measured totals].
- Per-object script cost on top: every object's `PostLoad` (`OnLoad`, `PlaceObjectOnLot`, `OnStartup`) and EA's
  `InteractionObjectPair.AddTuning` -> `Object.GetType` for each object (Dalexlol PR #854: 17 `GetType` hitches, 113.9 s,
  all inside world loads) [verified in his data; share per object not split].
- World-level work (terrain, routing, managed setup, save open) does not depend on lot count: ~35-40 % of the load.
- Per-lot share of a Sunset Valley load: ~40 % is `LoadLots` alone; with most of the script side ~50-60 % [inferred].
- A born-paged lot keeps its shell and renderer (Atlas born.inl BP-1 returns at the object layer), so it skips its
  objects' instantiation and their script post-load, not the 85-120 ms shell cost entirely [verified in born.inl header].

**Inferred gain (docs/51 §659):** skipped seconds ~= cloudable objects x 0.85 ms + their share of the script side.
- Pins as today (community lots only, Atlas `Born.Pin` classes, purchasable venues excluded): Atlas docs/036 expects
  0-10 % of lots skippable; for Sunset Valley ~1-2.5 s of 24 s (4-10 %).
- Pins lifted (P7) plus vacant residential lots: ~3-6 s (12-25 %) [inferred, upper range needs the P1 census].
- The P1 census (§6, RUN FIRST) replaces these ranges with counted objects per world. No timing run is planned.

## 2. Must-load set

One rule set, `mods/ts3fixes/src/CloudedCore.cs` (`Decide`, `kApiVersion` 1), ported from Atlas P1 `Refusal`
(PagedLots.cs:734-810) and `Born.Pin` / candidate filter (Born.cs:60-86, 425-436). Unknown = must-load: every fact
starts unknown, any unknown or exception refuses. In rule order:

| # | Must-load when | Why |
|---|---|---|
| 1 | world lot | world-level |
| 2 | active household unknown | unknown scope = household |
| 3 | active lot or pending active lot | household, camera start |
| 4 | household home; 5 household property | household untouched |
| 6 | houseboat lot | Atlas pin (houseboat crossing) |
| 7 | any Sim on the lot | Sims and their interactions stay real |
| 8 | within 250 m of a household Sim; 9 within 250 m of the camera target | household near, the view |
| 10 | a Sim refers to it (home lot, current or queued interaction target) | services, situations, roles with a Sim in flight |
| 11 | future world | EA world-start code walks every lot (Atlas docs/038 §2.2) |
| 12 | residential (P2 keeps it; vacant homes are a later package) | story progression moves families in |
| 13 | a household lives there | NPC residents need their home |
| 14 | purchasable venue type | real estate prices a lot by its contents |
| 15 | tomb room manager, apartment / buildable shell | world-start fixups |
| 16 | pinned object: rabbit hole, urnstone, `IHasWorldBuilderData`, a non-EA class, or a class with a world-start fixup (`ParkingSpace`, `Counter`, `Mailbox`, `ObjectSpawner`, `Bed`, `TV`, ... 32 classes) | fixups that run once at world start (Atlas docs/038 §5) |

Rule 10b, built 2026-12-04 (API 2, `ScriptRefers`): a lot that a role giver, situation or service request points at,
with no Sim present, is must-load. Sources [verified in the decompiled Sims3GameplaySystems]: every
`Situation.sAllSituations` entry's abstract `Lot`; every role in `RoleManager.sRoleManager.mRoles` through
`RoleGivingObject`'s `LotCurrent` (tourists are `RoleTourist : Role`, so they are covered); per lot
`Service.IsServiceRequested(lot)` over `Services.AllServices` (the public view of `mLotsRequested`). A walk that throws
makes the fact unknown = must-load. Not scanned: open-hours venues without a role or situation (venue type rule 14
already keeps purchasable ones) [inferred: no other script state holds a bare lot reference that drives a Sim there;
docs/51 §659].

Distance (rules 8 and 9) is now the lot rectangle (`CloudedCore.RectDist`, moved from Atlas `LotFootprint.RectDist`,
G-666): distance to the nearest point of the four `Lot.Corners`, 0 inside; no corners = the P1 centre minus 64 m rule.

Vacant homes (Rodney 2026-12-04): `Decide(f, vacantLater: true)` lets a residential lot with `Occupied == no` load
later; occupied or unknown occupancy stays must-load. The P2 caller must page such a lot in first when real estate
(buy / sell / price), move-in (household move, story progression move-in, `Household.MoveIn`) or Edit Town touches it.
The census logs the vacant-later gain beside the P1 answer (`vacant homes later +N lots +M objects`).

## 3. Architecture: option a (core in Modernization, Atlas calls it)

**Chosen: option a.** Option b (one source module compiled into both) builds two binaries that both patch the same
lot-vtable slot `0x0106528C` and both swap `SimRoutingComponent.DoRoute`; two owners of one hook site is the
conflict class this project spends most triage on, and a shared source tree still drifts per release. Rodney's rule
(one implementation, Atlas calls Modernization) settles it.

Who owns what:

| Layer | Modernization (ts3native + ts3fixes) | Atlas extends |
|---|---|---|
| Rules | `CloudedCore` must-load rules, pin classes | extra refusals (tiles, regions, multi-window), `FarM` per ring |
| Native skip | `[Clouded]` thunk on slot `0x0106528C`, world-file page-in, manifest | page sources: Atlas page files, OOP region store, tile-local pages |
| Progressive load | loader A budget, `CloudedBudgetMs`, decode-ahead worker | ring order, prefetch across tiles, predictive streaming |
| Fog | per-lot cloud while pending | tile fog, rings, imposters |
| Routing | crossing gate + route-around core (`DoRoute` chain) | long-route planner, region edges |
| Saves | per-save manifest (sidecar, never in the save) | page files as save data, tile-local records |

**Handshake.**
- Native: ts3native exports `ts3native_clouded` (pattern of `ts3native_caps` / `ts3native_autshadow`): `{ Version,
  Abi, Enabled, fn RegisterPageSource, fn RegisterPolicy, fn PageIn }`. Atlas already reads `ts3native_caps` through
  `GetProcAddress` (Atlas `native/atlas/oop.cpp:313-315`); the same gate reads `ts3native_clouded` and checks
  `Abi == 1 && Version >= <min>`.
- Managed: `Ts3Fixes.CloudedCore.kApiVersion` (const) plus a `CloudedApi.Register(...)` entry; Atlas binds once per
  world load by reflection into a typed delegate (the way Atlas Fog.cs already chains with ts3fixes `BlockedUse`).
- Hook ownership: ts3native owns the slot; Atlas `born.inl` stands down when `ts3native_clouded.Enabled` is set, and
  is deleted from Atlas once the first Modernization release with the API ships.

**Atlas on an older Modernization:** the dependency gate (Atlas: no fallbacks, stand down if missing) sees no
`ts3native_clouded` export or a lower `Version` / `kApiVersion`, logs one line, shows one notice, and Atlas's clouded
features (born, loader A, fog stages, crossing gate, prefetch) stay off. Nothing Atlas-side re-implements them.

**Release and packaging:** Modernization ships the core in `ts3native.asi` + `ts3native.ini` `[Clouded]` (all keys 0)
and `ts3fixes.package` (switches off). Atlas release notes name the minimum Modernization version and Clouded API
version. Rule changes bump `kApiVersion`; Atlas tests against the newest Modernization (always-latest rule).

## 4. Saves (pages are save data)

Current Atlas born-paged save path (Atlas Born.cs:21-24, 153-186; born.inl BP-2; built, never run in game):
- A lot still empty is saved empty (allowed). Per save, `ts3native\lw\<save key>\<world key>\born.<clock>.txt` names
  the empty lots and the world file (size, time, path); written to a temp file in the save's Pre handler, committed in
  Post (only when the save succeeded); newest 5 per world kept; a ledger lists every save key with manifests.
- A normal save is refused while a page-in is in flight (gate order 35); a travel save drains loader A first (order 10),
  a drain timeout blocks normal saves. A page-in that half-built a lot sets save-guard source 6.
- Load from a save: the manifest with matching game guid and clock -> those lots come back born and page in later.

So **a save made mid progressive load reloads correctly by design**: loaded lots are saved full, pending lots empty +
manifest, the lot in flight is refused or drained.

Missing (P6 closes them):
1. No game run of the save matrix (Atlas docs/007 §12).
2. A changed world file (EA patch, different install) refuses the manifest whole, and the lots stay empty: data loss
   for community lots. Modernization's version re-populates such lots from the current world file (it is the lot a new
   game would get) with one notice, instead of leaving them empty. **Decision for Rodney** (§8).
3. Save-time conversion is new: today a save load (one world-level stream, script state `+0x42 = 1`) is never skipped,
   so an existing save only becomes clouded after a save writes its cloudable lots empty + manifest. That needs a
   content check per lot (vanilla object count, class census, worth vs the world file, already recorded by Born);
   a lot the player changed is must-load (its page would have to be an Atlas page file).
4. Atlas P1 (page files) save-while-dropped gap (Atlas docs/020 243-244) stays Atlas's: it does not arise in the 2048
   core, whose only page is the world file.

## 5. Every Atlas speedup: does it help ordinary 2048 worlds?

From Atlas origin/main 952b8d5 (PRs #13-#51) and branches. All are off by default in Atlas.

| Speedup (Atlas PR) | Helps 2048? | Core to Modernization | Atlas keeps |
|---|---|---|---|
| Born-paged (docs/036, born.inl, Born.cs) | **yes**: load time and memory on any world (community lots) [verified: world-size independent code path] | skip thunk, world-file page-in, manifest, rules | page sources other than the world file |
| Loader A + `CloudedBudgetMs` (#27) | yes once born lots exist (budgeted per-tick init) [verified: loadera.inl only budgets paged lots] | per-tick init budget, clouded/visible switch | ring-ordered dispatch |
| DecodeAhead worker (#27) | yes with the above (CRC, index, script-stream unpack off the sim thread) [verified] | worker decode + CRC | Atlas page format |
| OwnReader (loadera.inl) | partly, loader A only [inferred] | sliced script-stream read | - |
| Prefetch (#28) | partly: lots within 3 x FarM ahead of the camera [inferred] | lot prefetch by camera / route | terrain-tile prefetch |
| Fog stages (#28/#31) | partly: a 2048 world is one tile, only per-lot clouds matter [inferred] | per-lot cloud | tile fog, rings |
| CrossGate (#28/#31/#40) | needed for correctness of P3 (routes into pending lots) [verified header] | `DoRoute` chain, queue jump for the waited lot | region-edge waits |
| Route-aware paging (#48/#51, in progress) | partly: more lots pageable [inferred] | after the Atlas lane lands: the impassable-footprint mark + `RouteAware.Check` classification | long-route planner |
| Adaptive slack scheduler (#44, Rebase.cs:945-953) | yes as a pattern: a budget from the tick's slack (33 ms target, 8 ms cap, 0 in heavy ticks) [verified code; only wired to the Rd census today] | generic slack-budget background scheduler in ts3fixes, used by P3 | Rd census before a slide |
| Script-field registry / Rd classify (#21/#29/#50) | no today: no use outside Rebase*.cs [verified grep]; a heap-scan user (dead-ref sweeps) could reuse it [inferred] | later, if a sweep needs it | slide |
| Tile-local storage (#26) | no: only when a world slides | - | all |
| SplitRender (#17/#43) | no: slide work only [verified PR] | the frame-begin budgeted-chunk hook is generic, no 2048 user yet [inferred] | all |
| NoBlackLayer, strip background / prebuild, gate cost (#13/#29/#32/#45/#47) | no | - | all |
| Lot distance `LotFootprint.RectDist` | helper | lot-rectangle distance (P1 census uses a centre + 64 m margin until then) | - |

## 6. Packages, by value to ordinary worlds

Each: own switch (default OFF), self-test, correctness queue on Sunset Valley (BP 10 min where the rules ask for it,
switch read-back, `scriptErrorsMax 0`, household untouched). Estimates are wall-clock with agents; game runs separate.

| # | Package | Switch | Work | Runs |
|---|---|---|---|---|
| P1 | Must-load census: rules in ts3fixes, one line per lot + summary at world load, changes nothing | `cloudedcensus` | **built** | `clouded-census-1204.json` (RUN FIRST, SV + BP, ~30 min) |
| P2 | Born-paged on a 2048 world in Modernization: port born.inl + Born.cs core to ts3native `[Clouded] Born` / ts3fixes `cloudedborn`; world-file loads first, then save-time conversion (§4.3); Atlas stand-down on the export | `[Clouded] Born=0`, `cloudedborn` | 4-6 h | 2 jobs: new game SV, save -> reload SV |
| P3 | Progressive load after the loading screen: loader A + decode-ahead worker in ts3native, nearest lot first, `CloudedBudgetMs` | `[Clouded] LoaderA=0`, `DecodeAhead=0` | 2-3 h | 1 job (all lots in, counts match) |
| P4 | Crossing gate + route-around core (after the Atlas route-aware lane merges; take its classifier, do not rebuild it); household Sims' destination lots load at once | `cloudedgate` | 3-4 h | 2 forced repros |
| P5 | Save while loading, then reload; world-file mismatch re-populate | in P2/P3 switches | 1-2 h | save matrix, 3 jobs |
| P6 | Pin lifting: replay each world-start fixup at page-in (`ParkingSpace`, `Counter`, `Mailbox`, ...), largest census pins first | per class in `cloudedborn` | 30-60 min per class | 1 repro per class |
| P7 | Slack-budget scheduler (Atlas #44 pattern) as a generic ts3fixes service; P3 budgets from it; Atlas Rd census calls it | `slacksched` | ~2 h | 1 job |
| P8 | Per-lot fog cloud while pending | `[Clouded] Fog=0` | ~2 h | 1 visual smoke |

P2 stays first (P1 is its measurement). P6 may move ahead of P3 if the census shows pins remove most lots.

## 7. Built in this lane (P1)

- `mods/ts3fixes/src/CloudedCore.cs`: `LotFacts`, `Decide`, reason names, `PinClass`, `EstimateMs`, `kApiVersion`.
- `mods/ts3fixes/src/CloudedCensus.cs`: `cloudedcensus` (tuning `kCloudedCensus`, default false), world-load handler;
  lines `cloudedcensus lot=0x... "<name>" community=<b> objects=<n> -> <reason>` and `cloudedcensus summary: world ...`;
  counters 1974-1979 (lots, cloudable, objects, cloudable objects, unknown-fact lots, check errors).
- Self-test `tools/selftest/cloudedcensus` (every fact x yes / unknown / out-of-range, rule order, pins, estimate).
- Builds `ts3fixes.clouded-load-1204` (switch off) and `ts3fixes.clouded-census-1204` (`kCloudedCensus=True`).
- Queue `tools/harness/queues/clouded-census-1204.json` (RUN FIRST + P1 correctness, dry-run OK, NOT RUN).
- API 2 (§2, §9): repinned to `ts3fixes.clouded-census2-1204`; the summary must carry `api 2;`.

## 8. Decisions (Rodney 2026-12-04)

1. World-file mismatch on reload (§4.2): **refill** the lots from the current world file, the way EA fills a lot it
   has never seen; never load them empty. Pure rule built: `CloudedCore.ReloadPlan` (same size and time = born,
   checked against the recorded count; changed or unknown = refill, counts recorded anew, one notice; lot gone = log).
2. Vacant residential lots: **may load later under fog**; real estate, move-in and Edit Town force them first
   (`Decide(f, true)`, §2).
3. Option a stands: Atlas PRs delete `born.inl` / loader A once Modernization ships the API.
4. No timing run: static evidence of the load-time gain is enough; correctness queues still apply.

## 9. P2 lane state (2026-12-04, second agent)

Built (managed, API 2, self-tested, census builds `ts3fixes.clouded-load2-1204` / `ts3fixes.clouded-census2-1204`,
census queue repinned in place before its chain started): rule 10b scan, rectangle distance, vacant-later policy,
`ReloadPlan`. NOT built: the native born core (`[Clouded] Born`), the `ts3native_clouded` export, the save manifest,
P3 and the Atlas handshake PR. Reason: the Atlas native half is not a self-contained module. `born.inl` (621 lines) is
an include of `pagedlots.cpp` (918) and uses its page-in `In()`, `OpenPackage`, `ScriptCtx`, `FindLot`, `Root()`,
the probe's internal-call registration and loader A (`loadera.inl`, 569); moving it is a ~2,100-line native port that
needs its own lane. Plan and order: `docs/handoff/clouded-p2-native-1204.md`.

Third agent (2026-12-04): native core built, default off: `native/ts3native/clouded.cpp` (`[Clouded] Born=0`,
`Verbose=0`; Steam 1.67 only; needs `[SaveWrite] Enabled=1`), the `ts3native_clouded` export (Abi 1), the skip thunk on
slot `0x0106528C`, the world-file page-in (Atlas `In()` born path), refill from the current world file when it changed,
residential rows flagged vacant, and the save manifest sidecar `ts3native\lw\clouded\<world key>\<game guid>\born.<ticks>.txt` (written by `SaveGameHook` after a save with result 0; newest 5; ledger). Keyed by game guid + clock ticks
instead of the save key: the native save hook cannot rebuild ts3fixes' save id key (I-660-4). Selftest `clouded-test.h`
(`selftest.exe --clouded`), mutation proofs on the active-lot refusal and the reload plan. Build `native.clouded-p2-1204`.
Atlas is unchanged (12-10 release guard); switch-over: `docs/handoff/clouded-atlas-switch-1204.md`. NOT built: ts3fixes
`cloudedborn` (mark, page-ins, vacant force-loads), queue `clouded-p2-1204`, P3: `docs/handoff/clouded-p2-managed-1204.md`.
Ledger §660.

Fourth agent (2026-12-04): managed half built, default off: ts3fixes `CloudedBorn.cs` (switch `cloudedborn`, tunings
`kCloudedBorn`, `kCloudedVacant` false; counters 1980-1987). Mark after a first-visit load with no born set (lot facts only,
`CloudedCore.MarkFacts`: household, camera and active facts are decided live); live must-load scan once a second (household /
near / Sims / role / unknown scope / no active household = page in, one per frame); fill nearest the camera first, live and
unpaused only, from a light tick's slack (`CloudedCore.SlackStep`: 33 ms target, 8 ms cap, heavy tick empties the bank; until
P3 one lot's page-in still lands in one frame, the bank keeps the average inside the slack). Load-first (Rodney 2026-12-04):
Edit Town pages every born lot in, Play Flow every vacant one; pre-hooks `Lot.MoveIn(Household,bool)` (any move-in),
`LotManager.SelectRandomLotForNPCMoveIn` (vacant born lots passing EA's structural filter, then the result),
`RealEstateManager.ChooseLot` (candidates, prices), `MovingDialog.Show` (vacant lots, prices). With born lots present the fill
runs whatever the switch says (never left empty). Native hook sites re-read on Steam 1.67 (capstone): all verified (V-660-1).
"New game from the menu" check: `run.profile.loadWorld` / `load_world state LiveMode` goes to live mode with no active
household (rule 2 then pages every lot in at once); the player path is the family picker (`load_world state PlayFlow` +
`picker_play`, repro `start-picker-existing` steps passed 2026-10-29), which queue `clouded-p2-1204` uses (NOT RUN).
Remaining: P3 (multi-tick loader + save gate), the census of furnished vacant homes without a mailbox (the vacant repro is
hollow without one), world-file-changed refill run (manual).

## 10. Rerun1 marks 0 and the save-load source (2026-12-04, fifth agent)

**Why rerun1 marked 0 lots.** The job was a new game from `Sunset Valley.world` (family picker), not a save load. Every lot
hit refusal 5: lot `+0x3A8` is the lot's inline stream context and its `+0` package is the world database that `0xC63500`
opens, the DBPF subclass vtable `0x01048DA0` (or PackedStream `0x00FFD790`), never the plain `0x00FB2600` the Atlas port
compared against [verified, docs/51 V-660-2..4; slot `+0x28` of both DBPF vtables returns `[ecx+0x24]`, of PackedStream
`[ecx+0x1C]`, capstone on Steam 1.67]. Fix: `ClSource` takes both DBPF classes (path `+0x24/+0x28`, a trailing terminator
trimmed); PackedStream stays refused (ClOpen reopens the path as `0xFB2600`). The open line now names the refused source's
vtable.

**The save-load path [verified, V-660-5, I-660-8].** New game and save load run the same native path
(`LoadGame_Impl 0x742AC0` -> `0xAABCF0` -> `LoadWorld 0xC6CF80`), and slot `+0x24` reads each lot's objects either way. The
difference is the script side: on a save load `BeginLoadObjects` reads the whole OBJS graph into one reader, and native
objects pair with their managed objects by a save-wide index queued while slot `+0x24` reads the lot; `EndLoadObjects` runs
every `PersistPostLoad` and then clears the reader. A lot skipped on a save load leaves its script objects unbound (invalid
`ObjectId`, post-load already run) and nothing is left to bind them to later. So a save-load lot is **never skipped**:
`ClWorldFile` (the source must end in `.world`) gives refusal 11 for a `.nhd` source, whatever the skip list says
[the `.nhd` source of a save load is inferred, I-660-8; the reload step of the queue proves it: its set must come from
`manifest-read`, not the thunk].

What does work on save loads today (built in §9, now reachable): a lot born in a new game and still empty at a save is
saved empty (allowed: it is the world file's lot, untouched) and listed in the manifest sidecar; the reload is a save load,
those lots are empty in the `.nhd`, the manifest puts them back in the set and they page in from the world file. Content
equals vanilla because a born lot never left the world file's state. Gate: `CloudedBornCheck("roundtrip")` walks every lot
on the world file's skip list (native `ListRow`) and requires its object count and class census to equal the vanilla
first-visit row, none pending (`cloudedborn: roundtrip listed N equal N differs 0 pending 0`).

**Born on an ordinary save (Rodney: content from the save's own lot data) - designed, NOT built.** Two seams:
1. **Deferred bind (the real one).** Pre-hook `LoadSaveManager.EndLoadObjects`: for each skipped lot keep its reader
   entries (the objects queued for the lot's save indexes, their task stacks) out of the clear and skip their
   `PersistPostLoad`; at page-in open the working-copy `.nhd` read-only (DBPF, same `ClOpen`), run slot `+0x24` with a
   context over it so EA queues the (id, index) pairs again, then bind them through the held reader and run their
   post-load. Unknowns (RUN-FREE RE first, ~1-2 h): the native code that queues (id, index) and calls `BindLoadedObject`
   (not traced, I-660-8), whether the working copy `.nhd` stays byte-stable until the next save, and which script
   objects outside the lot point into the held set (references from Sims, households, situations: those lots are
   must-load anyway by rules 7/10/10b). Before a save every pending lot pages in (the save rewrites every lot from
   memory, docs/26 §1.2), so the next save holds the lot's content and never loses it. Effort ~4-6 h + 2 runs.
2. **Page out after a full load.** Load as EA does, then drop the cloudable lots' objects and page them back in from a
   sidecar copy of the lot's resources; no load-time gain (the point of clouded load), memory only. Not chosen.

**Rerun2 marks 0 again (2026-12-04, sixth agent).** The sv job was a new game (load_world `Sunset Valley.world`, PlayFlow; script
context `+0x42` clear, so refusal 5, not 4), and every lot source was PackedStream `0x00FFD790`, a standalone package reader with its
path at `+0x1C/+0x20` (docs/51 V-660-8). `ClSource` takes it (`ClPathAt`); `ClOpen` still reopens the path as `0xFB2600` (inferred to work:
the `.world` is a DBPF; a page-in rc -6 in rerun3 would disprove it). Build `native.clouded-p2e-1204`, queue `clouded-p2-rerun3-1204` (NOT RUN).
Selftest case plus mutation proof (dropping the accept fails `clouded-test.h:64`).

**Rerun3 marks 0, third cause (2026-12-04, seventh agent).** Refusal 5 is gone; SV refused all 92 lots and BP all 82 with
reason 6 (not listed). That is the expected first visit: no skip list exists yet, the load keeps every lot, then the managed
mark writes the list for the next visit (`src vt 0` only means no refusal 5 happened; the second load reads the 0-lot list).
The fault is the mark: `CloudedCore.Decide` refused every lot. Cause [inferred, not logged per lot]: the pin class `Mailbox`.
Every residential lot holds a mailbox, so every vacant-home candidate ended `kPinned`; community lots end on Sims, roles,
rabbit holes and the other pins (census rerun1). Mailbox's only world-start fixup is the static `Mailbox.OnPostWorldLoad`:
alarms (global), a return listener on the active actor's home (household, never born), and a prune of destroyed objects from
every mailbox's invisible list. P6 for Mailbox: the pin is lifted and `CbPageIn` replays that prune on the paged-in lot
(`CbMailboxFixup`). The mark line now logs the refusal mix (`no-count`, reasons, `pin <object> n`), so rerun4 proves the
cause or names the next pin. Selftest case plus mutation proof (Mailbox back in the list fails "Mailbox pin lifted").
Build `ts3fixes.clouded-p2f-1204` (native unchanged, `native.clouded-p2e-1204`), queue `clouded-p2-rerun4-1204` (NOT RUN;
adds `mark world .. lots [1-9]` and a page-in with `left=[1-9]`).

## 11. Before clouded ships in Modernization (default off, then on)

| Missing | Effort (wall clock with agents; runs separate) |
|---|---|
| Rerun2 green (marks > 0, page-in census=ok, mid-fill save + reload, round trip) on SV + BP | queued: ~70 min run, ~15 min read |
| Born on ordinary saves (§10 seam 1: deferred bind, page-all before save) | RE 1-2 h, build 4-6 h, 2 runs |
| P3 multi-tick loader + decode-ahead worker + save gate (one lot per frame today) | 2-3 h, 1 run |
| Vacant-home census (furnished vacant homes without a pin class per world; is `kCloudedVacant` worth it) | ~30 min + census run |
| Edit Town / real estate / move-in force-load: built (§9); needs a non-hollow repro (a vacant born home) and an Edit Town job | ~1 h + 2 runs |
| Fog visuals (P8, per-lot cloud while pending; today an empty lot shows bare) | ~2 h + 1 visual smoke; needed before default on |
| Save round trip on big saves (BP big save, several save/reload cycles, travel) | ~1 h queue work + 2-3 runs (needs the save-load born seam to matter) |
| EA 1.69 parity (`clouded.cpp` is Steam 1.67 only: table rows for ~25 addresses, both DBPF vtables) | 2-3 h static RE + build + 1 EA laptop run |
| World-file-changed refill (manual today) | ~30 min harness key + 1 run |
| Default ON decision: correctness green on all above + the static gain (§1) | Rodney |

## 12. Why rerun4 marks 0 lots, and what can be deferred (2026-12-04, static, nothing built)

Rerun4 mark lines (new game, `kCloudedVacant` on, Mailbox pin lifted):

| World | lots | world lot | a Sim is on the lot | a Sim refers to the lot | role, situation or service |
|---|---|---|---|---|---|
| Sunset Valley | 93 | 1 | 37 | 1 | 54 |
| Bridgeport | 83 | 1 | 24 | 7 | 51 |

`Decide` returns the first failing rule (`CloudedCore.cs:70-91`), so each lot is counted once, under the earliest reason.

### 12.1 The 54 / 51 "role, situation or service" lots are a census bug

- [verified] `Service.IsServiceRequested(lot)` returns the lot's `mLotsRequested` entry, else the virtual
  `DefaultIsRequested()` (decompiled `Sims3GameplaySystems/Sims3.Gameplay.Services/Service.cs:307-314`, base `false` at
  `:328-331`). Exactly two services override it to `true`: `MailCarrier` (`Sims3GameplayObjects/.../MailCarrier.cs:127-130`)
  and `NewspaperDelivery` (`NewspaperDelivery.cs:122-125`). So `CldServiceRefers` (`CloudedCensus.cs:85-93`) answers yes
  for **every** lot, and rule 10b refuses every lot that survives rules 1-10. The 54 / 51 are "all the rest", not real
  references; the real role and situation counts are masked.
- [verified] Neither service ever dispatches to a non-household lot: `MailCarrier.NeedsAssignment` (`MailCarrier.cs:106-108`)
  and `NewspaperDelivery.NeedsAssignment` (`NewspaperDelivery.cs:107`) accept only the active actor's home, the active lot
  or the player home lot. Those lots are household-exempt (rules 3-5) already, so ignoring the two default answers is exact.
- [verified] Roles at the mark: on a new game `RoleManager.Load` clears `mRoles` (`Sims3GameplaySystems/Sims3.Gameplay.Roles/RoleManager.cs:46-63`)
  and the mark runs from the world-loaded event, so the role walk adds nothing at the mark [the mark running before
  `RoleManagerTask`'s first fill is inferred, docs/51 I-660-10].
- [inferred, I-660-9] Situations at the mark: none or nearly none on a new game before Play; any that exist carry a Sim in
  flight, which rule 10 already counts.
- The same bug hits the live path: `CbScan` re-decides each born lot once a second with the same `CldScriptFact`, so a marked
  lot would page in at once. And the in-game census (§9, rerun1: SV 21, BP 32 "role, situation or service") has it too.

### 12.2 Role givers: a correctness gap the mark does not see

[verified] `RoleManagerTask` fills object roles by walking `Queries.GetObjects<IRoleGiver>()` (`RoleManagerTask.cs:60`,
`:295-298`). An `IRoleGiver` on a deferred lot is not in the world, so its role (bartender, pianist, stylist, register
clerk, ...) is never filled: not EA-equal. The mark sees no role at a new game (12.1), and only some role-giver classes are
pinned today (`BarProfessional`, `PoolBar`, `VelvetRopes`; `BarAdvanced` through `IHasWorldBuilderData`). Unpinned
role givers [verified by class declaration]: `BaristaBar`, `FutureFoodSynthesizer`, `Piano`, `StylingStation`, `TattooChair`,
`KissingBooth`, `ShowStage`, `BotShopRegister`, `ShoppingRegister`. Fix options: (a) pin any `IRoleGiver` object (one type
test in `CldFacts`, exact, costs those lots); (b) page in a born lot whose census holds a role giver before its role window
opens (`IRoleGiverExtended.GetRoleTimes` / `RoleData.IsValidTimeForRole`, the checks at `RoleManagerTask.cs:283-290`), from
the live scan, ahead of the task's next fill [exactness of (b) depends on the task's fill period, I-660-11].

### 12.3 Situations created later

[verified] `Situation`'s base constructor adds itself to `sAllSituations` (`Sims3GameplaySystems/Sims3.Gameplay.Autonomy/Situation.cs:94-105`)
while `Lot` is an abstract getter the subclass fills after (`:63`), so there is no single constructor hook that knows the lot.
Coverage today: the 1 s live re-decide (rule 10b) plus rule 10 (a Sim's queued target) and the destination page-in. Gap
[inferred, I-660-12]: a situation that reads the lot's objects in the same tick it is created (before a Sim queues anything)
would see an empty lot. On a new game and in ordinary play the lots this concerns are community venues, which also hold
role givers or rabbit holes (pinned), so the practical exposure is small; a counter (`situation on a pending born lot`)
should prove it before default on.

### 12.4 The 37 / 24 "a Sim is on the lot" lots: NPC homes

[verified in the logs' order] At a new game every NPC household is instantiated at home, so its home lot fails rule 7 (and
rule 13, `Occupied`, behind it; vacant-later only lifts `Occupied == no`). Deferring such a lot while its Sims exist means
Sims standing on an empty lot (no beds, fridge, doors): their autonomy, needs and routing differ from EA, and paging in "on
demand" is every tick they are home. The only exact way is not to instantiate those Sims at load either, which is the far-Sim
work (Dalexlol FX / FS / FM, Atlas docs). **Out of scope for Modernization.** A partial (defer an NPC home while all its
residents are away at work) has no load-time gain, since at load they are home.

### 12.5 Options ranked

| # | Option | Lots gained (SV / BP) | Effort | Exactness risk |
|---|---|---|---|---|
| O1 | Service fact: skip `MailCarrier` and `NewspaperDelivery` defaults (keep explicit `mLotsRequested` answers of every service); log every failing rule per lot in the mark (not only the first) | unblocks all 54 / 51 to rules 11-16; cloudable after it unknown, estimate 5-20 each [inferred: parks, beaches, fishing spots, empty-of-pins venues and vacant homes without `Bed`/`Counter`/`TV`] | ~30-45 min + 1 rerun (the mark logs the answer) | none (12.1: both services only serve household lots) |
| O2 | Role givers: (a) pin `IRoleGiver` now; (b) role-window page-in later | (a) costs the few lots with role givers; (b) wins them back | (a) ~10 min, with O1; (b) ~1-2 h + 1 run | (a) none; (b) low, I-660-11 |
| O3 | P6 replays for the next pins the O1 mark names (likely `Bed`, `Counter`, `TV` in vacant furnished homes) | vacant furnished homes: unknown, the O1 log counts them | ~30-60 min per class + run | medium per class (each fixup must be replayed exactly) |
| O4 | Situation-on-pending-lot counter, then a hook if it ever fires | 0 (guard) | ~30 min | closes I-660-12 |
| O5 | NPC homes | 37 / 24 | far-Sim scale | out of scope (12.4) |

### 12.6 Recommendation

Build O1 + O2(a) together on `bugfix/clouded-born-mark-1204` (one build, ~1 h with the selftest case: a lot with no
explicit request and only the two default services must decide `cloudable`; mutation: restoring the default answer refuses
it), then rerun the rerun4 queue. Its per-lot multi-reason mark line gives the real gain and names the next pin classes for
O3. Add O4's counter in the same build. Do not start NPC-home deferral in Modernization. If O1 shows fewer than ~5 cloudable
lots per world, clouded load in Modernization rests on O3 (vacant furnished homes) and on save-load born (§10 seam 1), and
the default-on decision (§11) should wait for those numbers.

### 12.7 Built (2026-12-04, branch `bugfix/clouded-born-mark-1204`, ts3fixes `clouded-p2g-1204`, queue `clouded-p2-rerun5-1204`, NOT RUN)

- O1: `CloudedCore.ServiceCounts` skips the default answer of `MailCarrier` and `NewspaperDelivery` (an explicit per-lot request of any service still counts); `CldServiceRefers` uses it for the census, the mark and the live re-check (all three share `CldScriptFact`). The explicit request is read through reflection; a missing field counts as none (both services serve household lots only, 12.1).
- Refusal log: per refused lot one line `cloudedborn: refused lot=0x.. objects=N rules: <every failing rule> | pins: <classes>` (capped at 40 per mark), and one `cloudedborn: mark blockers` line with lots per failing rule, lots per pin class and the sole blocker per lot (the next class to replay for O3). `CloudedCore.AllReasons` (first entry equals `Decide`). Census and mark name every pin of a lot; the live scan keeps the early exit.
- O2(a): pin classes `Piano`, `ShoppingRegister`, `BaristaBar`, `ShowStage`, `FutureFoodSynthesizer`, `StylingStation`, `TattooChair`, `KissingBooth`, `BotShopRegister`. `kApiVersion` 3.
- O4: counter `[1992]` (registry slots 1992-1993): situations first seen by the 1 s scan while their lot is still born; logged as `sitpending` in the status and the `cloudedborn: counters` line after the round trip. The seen-set holds only live situations and is cleared at world start and quit.
- Selftest `tools/selftest/cloudedcensus`: service default, explicit request, nine pin classes, `AllReasons`. Mutations (each fails): `ServiceDefaultIgnored` returns false (4 FAIL), `ServiceCounts` ignoring the chain (3 FAIL), `Piano` dropped from the pins (1 FAIL).

## 13. Rerun5: the mark works (SV 16, BP 2 lots), page-in does not (2026-12-04, triage, static)

Logs: `probe-out/queue/clouded-p2-rerun5-1204-2026-12-04-{sv-clouded-p2-1048,bp-clouded-p2-1101}-ts3native.log`.

1. **The status counters were not ours** [verified in code]. `UnseenOutfitDefer.cs` indexes `kOd = 1981` .. 1999 (its registry row
   named only the contributor range 2570-2588), so `registry.ts reserve` handed 1980-1987 and 1992 to cloudedborn. With
   `unseenoutfitdefer` on, "ok / failed / refills / manifests / unknown / differs / sitpending" were outfit-defer counts. Proof: the
   first status of both jobs reads `left 0 ... sitpending 2` while no lot was born (`CbScan` never runs with 0 born lots). So
   `failed 114`, `failed 16`, `sitpending 9` and `sitpending 7` say nothing about clouded. Fix: cloudedborn moved to 1952-1961; the
   registry lists 1981-1999 for unseenoutfitdefer. The native lines are the ground truth for rerun5.
2. **`foreign-objects ... objects=2` (SV 10 + BP 2 vacant lots) is EA's `Lot.EnsureLotObjects`** [verified: EA script, and the
   lots' census `e0d1208f` equals the census of `Mailbox` + `TrashcanOutside`, hash checked by brute force over every class name].
   `LotManager.PostLoadLot` runs `EnsureLotObjects` after each lot's load; on a skipped residential lot it creates a fresh mailbox
   and trash can, so the lot is not empty and the native page-in refuses it (-7) forever (also after the save: the manifest keeps
   them, `left 13` / `left 2`). These 12 lots held nothing else: skipping them gains nothing. Fixes: the mark skips a lot whose objects
   are all of the ensure classes (`CloudedCore.EnsureOnly`, `ensure-only N` on the mark line); a -7 lot whose objects are only
   ensure-class placeholders and has no household gets them destroyed (unused only) and pages in; the world file brings its own.
   The SV community lots with 1-2 foreign objects (`0908001d21c2c960`, `0908001d2809f2b0`, `0908001fdb5cdc40`) are handled the
   same when those are ensure classes; otherwise `cloudedborn: foreign lot=.. classes ..` names them [inferred: post box / trash can].
3. **rc=-21 (`objects=18 vanilla=39`, `8 vanilla=27`)**: -21 = the lot load ran and the native object count differs from the mark's
   [verified, `ClPageInImpl`]. The mark counted after `EnsureLotObjects`; native counts before it. That explains at most a few
   objects; the missing 21 / 19 are not explained [open, inferred candidates: a second resource group per lot, or world-start code
   creating children]. Fix: `CbPageIn` runs `EnsureLotObjects` (EA's post-load step) before the check and takes a -21 as 0 when count,
   census and worth then equal the mark. For the rest the evidence is now logged: `cloudedborn: marked lot=.. classes ..` per marked
   lot (vanilla classes) and `cloudedborn: differs lot=.. classes ..` after a page-in, so rerun6 names the missing classes.
   Correctness note: a -21 lot still leaves the set with fewer objects than vanilla (native `ClDoneImpl` behaviour) and is saved
   that way; rerun6 must show `differs` 0 before any default-on talk.
4. **`rc=0 objects=2 vanilla=2 census=differs`** (`f57b0023fe0b9190`, vanilla classes `PlantBoxwood` + `TreePalmDate` by the same
   census brute force): the count matched, so the class census or the lot worth differed; the managed line that says which went
   only to the 40-line ring [verified]. It now goes to ts3native.log with both censuses and worths [cause open].
5. **Thunk why codes** [verified, `kClWhy` / `ClWhy`]: 6 = not listed (first visit 92, second 76 + 16 skipped), 4 = script-context
   load flags set, which is the save load (92: every lot refused, as §10 requires; the set comes from the manifest). `src vt` is only
   written on a refusal 5; none happened, so 0 is expected, not a missing source class.
6. **sitpending** is counter pollution (1). Whether situations start on pending lots is unproven until rerun6 reads slot 1960.

Build `ts3fixes.clouded-p2h-1204` (native unchanged `native.clouded-p2e-1204`), queue `clouded-p2-rerun6-1204` (NOT RUN, SV only). BP now
marks 0 lots (both were ensure-only), so its repro would be hollow: dropped from rerun6 until the mark finds a BP lot.

## 14. Rerun6: page-in loads, the check ran too early (2026-12-04, triage, static)

Log: `probe-out/queue/clouded-p2-rerun6-1204-2026-12-04-sv-clouded-p2-1120-ts3native.log`. Status after game 1:
`left 5 marks 0 ok 11 failed 0 refills 0 forced 10 manifests 0 unknown 0 differs 11 sitpending 0`.

1. **marks 0, left 5: harness bug, a stale skip list** [verified, log + file times]. `lw\clouded\skip\Sunset_Valley.world.txt` was
   written by rerun5 (18:50, build p2g, 16 lots) and nothing deleted it, so rerun6's game 1 read it (`clouded: born list
   Sunset_Valley.world.txt lots=16`, `born lots 16`) and was a born game, not the first visit: `CbMark` runs only when the set is
   empty, so no mark line and `marks 0` (the slot move to 1952-1961 is fine). `left 5` = 16 - 10 Play Flow - 1 must-load at the
   status step, 10 s into live (the fill had not run). The list also predates p2h, which no longer marks ensure-only lots: 10 of its
   16 lots were Mailbox + TrashcanOutside only. Fix: `CloudedBornCheck("clean")` (native `Mark(4)`: deletes every skip list) is the
   first step of repros `clouded-born-sv` / `-bp`, at the main menu.
2. **forced 10 is by design** (§8 decision: Play Flow pages every vacant born lot in at once, `CbPageAll("play flow")`).
3. **census `811c9dc5` on every page-in, objects=4 vanilla=2: our bug, the check ran before script init** [log verified; mechanism
   inferred from Atlas docs/023 §9.8.2, verified there]. `811c9dc5` is the FNV-1a offset basis, the census of an empty class list:
   right after the native load, `Lot.GetObjects` (a native query by lot id) saw none of the lot's objects, also on the -21 lots with
   8 and 18 native objects. The load binds the script proxies; their init (`ScriptProxy.PostLoad`: `OnLoad`, `PlaceObjectOnLot`,
   `OnStartup`) runs in the host's next simulate pass. So `EnsureLotObjects`, called in the same script call, counted 0 mailboxes
   and 0 trash cans and created a second pair next to the world file's own: the doubled placeholders (4 = 2 + 2, same worth). EA's
   own `PostLoadLot` did not add any during the page-in (else the count would be 6). The worth gap of `f57b0023fe0b9190`
   (3900/5640) and the -21 count gaps (8/27, 18/39: the mark counts after init, `OnStartup` children included) have the same
   cause [inferred]. Fix: `CbPageIn` calls `Done` at once and queues the lot; `CbRunChecks` (each frame, also after the last born
   lot) waits until `CloudedCore.CheckReady` (two passes and lot queries see as many objects as the native list, cap 60 passes),
   then runs `EnsureLotObjects` + recompute and the check. The native `pagein-native ... census=` field is now always `ok`; the
   managed `cloudedborn: pagein ... passes=N ... census=` line is the result. Self-test + mutation (`passes >= 1`) in
   `tools/selftest/cloudedcensus`.
4. **Open.** (a) Lot `6c11001be6105fc0` stayed 2/2 after our `EnsureLotObjects` (no pair added) [cause open]. (b) The first hooks
   (`Lot.MoveIn`, NPC pick, `RealEstateManager.ChooseLot`, `MovingDialog.Show`) page a lot in and hand it to EA in the same call,
   before script init: EA's predicates then see an empty lot [inferred, same mechanism]; Play Flow pages vacant lots in long before
   a pick, but a must-be-exact fix needs the init to run first. (c) NRaas ErrorTrap logged 7 `SimDescription Removed` (Flores,
   Curious) and 3 destroyed doors at the save; other non-clouded runs show the same kind of entries, not proven ours or EA's.

Build `ts3fixes.clouded-p2i-1204` (native unchanged `native.clouded-p2e-1204`), queue `clouded-p2-rerun7-1204` (SV only: BP marks 0).

## 15. Rerun7 failed at the main menu: stale lists now deleted before launch (2026-12-04)

Rerun7 FAILed in 1.3 min: step `CloudedBornCheck("clean")` runs at the main menu, where the native born gate is not live: `cloudedborn: REFUSED native born not live` [repro bug]. Fix: the step is gone; the job key `clearUserDirs: ["ts3native/lw/clouded/skip"]` (queue.ts, game closed, files only, `ts3native/` paths only) deletes the stale born lists before launch. Queue `clouded-p2-rerun8-1204`.

## 16. Rerun8: first exact page-in; ponds, random fruit, save-load tomb rooms, refill-always (2026-12-04, triage, static)

Log: `probe-out/queue/clouded-p2-rerun8-1204-2026-12-04-sv-clouded-p2-1152-ts3native.log`. First exact page-in:
`pagein lot=0xF57B0023FE0B9190 ... objects=2 vanilla=2 worth=5640/5640 census=equal`. FAIL: `status left 3 marks 1 ok 1 failed 23 ... differs 0`.

1. **3 lots -7 `foreign ... classes LotPond`: the ponds are lot content made outside the object layer** [verified, EA script +
   log]. No script code creates `LotPond`; its `OnStartup` binds itself to a terrain pond through `World.GetAllPondIds` /
   `GetPondInfo(...).mObjectID`, so the engine makes one `LotPond` per terrain pond of the lot. The born skip leaves out only the
   lot's object layer (vtable +0x24), so the ponds still appear on the skipped lot, and the vanilla count (marked classes
   `LotPondx2` / `LotPond`) includes them. They must not be destroyed (the layer does not bring them back). Fix: the -7 path
   takes a lot whose objects are only EnsureLotObjects placeholders and ponds (`CloudedCore.WorldContentOnly`), destroys the
   placeholders as before, keeps the ponds and announces them to native (`Mark` op 5: the next page-in of that lot may find exactly
   that many objects, `ClBeforeOk`); the check (vanilla count includes the ponds) catches a layer that brought a second copy. The mark
   also skips lots holding only placeholders and ponds (no gain).
2. **`why=must-load: tomb room or apartment shell` in game 2: a save load gives every lot a TombRoomManager** [verified, EA
   script]. `Lot`'s object-group post-load attaches an empty `TombRoomManager` to every lot with saved data; only the world-builder
   first visit (`TombRoomManager.LoadWorldBuilderData` -> `CreateOrRemoveTombRoomManagerFromLotAsNecessary`) prunes them. So after a
   save every born lot read "tomb room"; at the mark (first visit) the fact was right. Fix: the fact is EA's own test, the lot holds
   a `TombRoomMarker` (a pin class, so a marked lot has none).
3. **2 lots rc=-21 off by one object: one `Ingredient` (fruit) fewer, random per EA load** [verified, EA script + log class
   lists `Ingredientx14` -> `x13`, `x9` -> `x8`]. `HarvestPlant` grows a Gaussian count between `NumHarvestablesMin` and `Max` with
   random quality, and `SoilAutoPlant` starts its plant Mature or Harvest by coin flip, so two vanilla loads of the same lot differ.
   Fix: objects hanging on a `Plant` (fruit) are left out of the mark's count, census and worth (worth minus their `Value`) and of the
   check and the round trip; the mark and pagein lines say `random=N`. The differs line now has `diff missing X; extra Y` against
   the mark's classes (kept in memory for the session). Worth minus `GameObject.Value` equal to the native lot worth's share of the
   fruit is [inferred]: a mismatch shows as `differs` (fails closed).
4. **`failed 23`** counted attempts: 2 lots at -21 plus every 5 s .. 5 min backoff retry of the 3 -7 lots (counters persist across
   the two games). It now counts each failing lot once per load.
5. **Every save reload was a refill (no count check)** [verified, capstone on `out-clouded-p2d\ts3native.asi` 0x10044B01..B2A:
   no compare between the stat and the refill branch]. `ClReloadPlan(size, time, ClStat(src, &cs, &ct), cs, ct)` let MSVC read
   `cs` / `ct` (0) before the stat; every manifest-read line of rerun5-8 says "world file changed" on an unchanged Sunset
   Valley.world (size and time checked). Fix: `ClPlanFor` stats first; the new build compares (0x10044B69..B7B). The selftest case
   covers the plan of an unchanged file; it does not catch the old argument order (MSVC evaluated it the other way in the test
   build), the disassembly check does.
6. **Dalexlol PR #902 (docs/901 §5) applied** [contributor data, checked]: (a) "skip only a lot equal to the world file that the
   save wrote empty" is the design already: the native skip refuses every save load (refusal 4 / 11), and a reload takes only
   manifest lots that are still empty (or foreign = ponds); fix 5 restores the count check on them. (b) `IRoleGiver` pinned by
   interface (`CldPinOf`; `RoleManagerTask` walks `Queries.GetObjects<IRoleGiver>()`, verified in 12.2), so role givers outside
   the nine class pins are covered. **Not applied, listed** (`docs/data/clouded-hot-type-pins.csv` on PR #902, coverage by class
   name [inferred]): `IShowController`, `UnchartedIslandMarker` (repeating alarms), `FishingSpot`, `DiveWell`,
   `IUnderwaterCaveDestination`, `IFieldTrippable` (world-wide destination picks), `Plant` / `Soil` / `LotPond` (weather and
   garden events), and the rest of the 54 (visuals, collectibles, spawn points: a pending lot lacks them until page-in). Next: a
   hierarchy pass over the 54 (docs/356 O1) to decide pin vs page-in trigger per type; `FishingSpot` / pond lots are the likely
   first (the marked SV lots are fishing parks).

Builds `native.clouded-p2f-1204` + `ts3fixes.clouded-p2j-1204` (kCloudedBorn, kCloudedVacant True), queue `clouded-p2-rerun9-1204`
(SV only: BP still marks 0; `clearUserDirs` as rerun8). Open: whether the layer load next to the ponds gives exactly the vanilla
count (rerun9 requires `pagein lot=0x0908001FDB5CDC40 ... census=equal`); the worth subtraction (3).

## 17. Rerun9: 5 of 6 lots exact; script spawns on a born lot (WeatherStone) stay beside the layer (2026-12-04, triage, static)

Log: `probe-out/queue/clouded-p2-rerun9-1204-2026-12-04-sv-clouded-p2-1241-ts3native.log`. Five marked lots page in with
`census=equal` (pond lot `0x0908001FDB5CDC40` included: the layer next to the kept ponds gives exactly the vanilla count, §16 open
point closed). FAIL: `status left 1 marks 1 ok 5 failed 2`, the sixth lot:
`foreign lot=0xF57B0023FE0B9190 objects=1 classes WeatherStone` then `pagein ... why=must-load: near a household Sim rc=-7`, in both games.

1. **The WeatherStone is a Seasons script spawn, not lot content** [verified, EA script]. Live-mode entry (`LiveModeState`, also the
   intro tutorial) calls `Responder.TrySpawnWeatherStone` -> `WeatherStone.TrySpawnWeatherStone`: with Seasons installed and enabled,
   outside travel worlds and the tutorial, when no stone exists, it creates one stone out of the world, picks a random community lot
   (not a port), places it with `FindGoodLocation` near the lot position (routable, empty tiles preferred, grass/dirt/sand) and adds
   it to the world (up to 10 lots tried). The mark runs before live mode (marked classes `PlantBoxwood,TreePalmDate`), so the vanilla
   count never holds it; the stone landed on the born lot, whose layer was skipped, so FGL saw an empty lot.
2. **The general mechanism**: the born skip leaves out only the lot's object layer. Everything on a born lot before its page-in was
   therefore made by something else, in three kinds: (a) `Lot.EnsureLotObjects` placeholders (closed class set, §13: destroyed, the
   layer brings its own), (b) terrain ponds (`LotPond`, §16: kept, in the vanilla count), (c) **any other object = made by script
   after the load** (WeatherStone at live-mode entry; also anything a world-start or gameplay pass drops on a random lot, a Sim leaves
   behind, and so on). There is no single EA pass to enumerate: the static sweep of every script DLL for code that creates an object
   and adds it to the world on a lot it picks from `LotManager` (all EPs/SPs/store) finds 24 files, from rabbit holes and careers to
   vehicles, so a class list would always miss one. The rule covers kind (c) by what it is, not by class: it stays beside the layer.
3. **Fix (ts3fixes.clouded-p2k-1204)**, the -7 path (`CbClearEnsure`): when script sees every native object on the lot
   (`CloudedCore.KeepBeside`: native count == placeholders + ponds + spawns; a native object whose script init has not run keeps -7
   and a later retry), placeholders go, ponds and spawns stay, native is told to load next to all of them (`Mark` op 5 with ponds +
   spawns), and the spawns' ids are kept for that lot's check (`cloudedborn: kept lot=.. spawns=N classes ..`). The check (`CbState`)
   leaves kept spawns out of count, census and worth (worth minus their `Value`, as for the fruit: [inferred], a mismatch reads
   `differs`). After the check (`CbSettleKept`): each kept spawn the layer now overlaps is moved by EA's `FindGoodLocationNearby`
   from its own spot (ignoring itself; its `SamePosition` pass tests the current spot first [verified, EA script], so a free spawn
   stays put); a spawn in use, slotted, a vehicle (may be a household car) or out of the world is never moved. A kept spawn whose
   class the layer also brought (`CloudedCore.SpawnTwins`: a create-if-missing spawn the layer now duplicates) makes the page-in read
   `differs` (fails closed, `kept-settle ... twins=N`). Household lots are never born and never reach this path.
4. **Second game `objects=2 classes WeatherStone`**: native counted 2 objects, script saw one stone, at load before live mode. With
   the fix this is `KeepBeside` false (native-only object, init pending): -7 once, then the backoff retry finds both visible
   [inferred; rerun10 shows it]. Side note [verified, EA script]: `sInstance` is set only by `TrySpawnWeatherStone` and never on
   load, so every live-mode entry after a save load can spawn another stone while the saved one stays (EA bug, no switch yet;
   candidate: bind `sInstance` to a loaded stone in `OnStartup`).
5. **The missing required lines were not the fix**: the repro stops at the first failed `mustMatch` (step 15, status after the
   reload), so `roundtrip ...` and `counters ...` (step 16) never ran. `cloudedborn: npcpick lot` ran in game 1 but answered only to
   the reflect call; `logRequire` reads ts3native.log (0 hits in every rerun so far), so `npcpick` now logs its line too.
   `clouded: born pagein-native ... rc=0 ... left=[1-9]` was met only when a lot without fruit paged in first: native compares its
   count right after the load, before script init, so every fruit lot reads -21 and the managed check decides (§13/§14). The
   require now takes `rc=(0|-21)`.

Builds `native.clouded-p2f-1204` (unchanged) + `ts3fixes.clouded-p2k-1204` (kCloudedBorn, kCloudedVacant True), queue
`clouded-p2-rerun10-1204` (rerun9 + `pagein lot=0xF57B0023FE0B9190 ... census=equal`, `kept lot=`, forbid `twins=[1-9]`).
Self-tests: `KeepBeside`, `SpawnTwins` (mutations `==` -> `>=` and `>` -> `>=` each FAIL). Open: the worth subtraction for kept
spawns (3) and the game-2 native-only object (4).

## 18. Rerun10: all 6 born lots exact; the reload poll could not hold, the save came after the fill (2026-12-04, triage, static)

Log: `probe-out/queue/clouded-p2-rerun10-1204-2026-12-04-sv-clouded-p2.log` (+ `-1329-ts3native.log`). Game 2 pages every born
lot in with `census=equal` (WeatherStone lot `0xF57B0023FE0B9190` included, §17 fix works); after the reload
`status left 0 marks 1 ok 6 failed 0 ... differs 0`. FAIL after 31.7 min:
`reflect_call until [{"path":"result","equals":0}] not met in 1200 s: 0`, plus missing `manifest-written` / `manifest-read`.

1. **The poll was a harness bug** [verified, code]: `reflect_call` answers the method's bare value (`CloudedBornLeft` = int 0);
   the runner (`repro.ts`, `repro-loop.ts`) read path `result` on it, which is undefined, so `equals 0` never held although left
   was 0 at the first poll. Fix: path `""` = the whole answer (self-test: bare 0 holds with `""`, times out with `result`; the
   mutation that drops the `""` case FAILs). The runner also checks `mustMatch` on the first answer, before the poll, so a
   reload that starts with born lots would fail `status left 0` at once: the poll is now its own step before that match.
2. **The manifest lines were a hollow save** [verified, log]: the background fill paged the last lots in within ~1 s of
   `npcpick` (`pagein-native ... left=0` at log line 3593), 45 s before `save_game`, so the save had no born lot; native writes
   no manifest then (`ClSavePost`: no line without lots or a set), the reload found none and ran the mark (`mark-refused`,
   a forbid hit too). Not a fix result.
3. **Fix (ts3fixes.clouded-p2l-1204, harness only)**: `CloudedBornCheck("hold")` stops the background fill (not must-loads near
   household Sims) until the world ends; world load and quit clear it, so the reload fills. Repro `clouded-born-sv` / `-bp`:
   `hold` right after game 2's load (mustMatch `hold left [1-9]`), `status left [1-9]` right before the save, then after the
   reload the `CloudedBornLeft` poll (path `""`) and `status left 0`. Queue `clouded-p2-rerun11-1204` (rerun10 + p2l + require
   `cloudedborn: hold left [1-9]`). Dry-run clean, NOT RUN. Open: a must-load near a household Sim could still page every
   born lot in before the save (rerun10: only 1 of 6 was must-load); the pre-save `left [1-9]` check FAILs that run as hollow.

## 19. Rerun11: two pond lots left out of the manifest came back with only their pond (2026-12-04, triage, static)

Log: `probe-out/queue/clouded-p2-rerun11-1204-2026-12-04-sv-clouded-p2-1421-ts3native.log`. The save landed mid-fill as §18
designed (`hold left 6`, `status left 4` before the save). FAIL: `roundtrip listed 6 equal 4 differs 2 pending 0
[0x0908001D21C2C960 objects 1/54 census 107acca7/9c2184e9; 0x0908001D2809F2B0 objects 1/46 census 107acca7/b6d96cb8]`.

1. **Cause [verified, log + code].** 4 lots were born at the save, but `clouded: born manifest-written lots=2`. `ClManifestWrite`
   kept a set lot only when it held 0 objects or was flagged foreign. The two failing lots are fishing parks whose marked classes
   include one `LotPond` each: the terrain pond is made outside the object layer, so it is on the lot while it is born (§16). The
   foreign flag is set only by a page-in attempt that ends -7; with the fill held, no attempt ran, so the lots were count 1, not
   foreign, and left out. EA saved them with only the pond, the reload (`manifest-read lots=2 of 2`) did not list them, and they
   stayed as saved. Census `107acca7` is not the empty lot (that is `811c9dc5`, §14): it is FNV-1a over exactly one class
   `Sims3.Gameplay.Pools.LotPond` [verified, hash computed]. The 2 listed lots (0 objects) paged in `census=equal`.
2. **Answers to the brief.** The manifest was written and read; the 2 lots did not match it because the write rule dropped them;
   the refill itself works (the 2 listed lots and every rerun9/10 pond lot), and EA's save record does not win over a refill.
3. **Fix (native.clouded-p2g-1204).** A lot still in the set never had its object layer loaded: `ClPageInImpl` refuses -7 before
   the load, and `ClDoneImpl` takes the lot out on any other end. So everything on it is not world-file content (terrain ponds,
   `EnsureLotObjects` placeholders, script spawns). `ClManifestRow`: every set lot found in the world is written, flagged foreign
   when it holds objects; a lot not found is dropped. `ClReloadTakes` (the old reload rule, now a function): a listed lot is taken
   when empty (foreign cleared) or foreign; a non-foreign listed lot with objects (filled after an earlier manifest) stays as
   saved. On the reload the lot holds its saved pond, native page-in returns -7, the managed -7 path (`CbClearEnsure`: placeholders
   destroyed, ponds and spawns kept, `Mark` op 5) loads the world file next to them: the same path as a fresh game (§16, §17).
4. **Design choice: manifest, not fill-before-save.** Paging every born lot in before EA writes would also be correct, but it
   costs the save time of every pending lot (rerun10: 6 lots, 16-35 ms each plus the script-init passes; a big world holds
   hundreds) and takes the gain away from the next load, which is the point of clouded load. The manifest path is the recorded
   design (§4, §10, Dalexlol #902 rule "skip only a lot equal to the world file that the save wrote empty": a born lot is never
   changed by the player, its only objects are ones EA or script makes again), and the fix is one rule. The EA save holds no
   mod data: the lot is saved as it is in memory (pond or placeholders only); the sidecar names it. A save loaded without the mod
   keeps those lots as saved (EA-valid, no layer content): unchanged from §4, Rodney's accepted trade.
5. **Household.** Household lots are never born (rule order in `CloudedCore.Decide`), so they never reach the manifest; the
   managed -7 path also refuses any lot with a household.
6. **Tests.** Native selftest `clouded-test.h` (manifest rows + reload rule, write-then-read of the rerun11 lot). Mutations, each
   FAILs the selftest: the old write rule (count > 0 not foreign = dropped), no foreign flag on write, a lot not found written,
   reload takes a non-foreign lot with objects, reload keeps the foreign flag on an empty lot.

Queue `clouded-p2-rerun12-1204` = rerun11 with `native.clouded-p2g-1204` (ts3fixes `clouded-p2l-1204` unchanged). Dry-run clean,
NOT RUN. Pass proof: `roundtrip ... differs 0 pending 0` after a save made with born pond lots.

## 20. Rerun12: save mid-fill round trip 6/6 equal; the kept line needs a forced spawn (2026-12-04, triage)

Logs: `probe-out/queue/clouded-p2-rerun12-1204-*`. The §19 fix works: after a save made mid-fill (`manifests 1`) the reload reads
`cloudedborn: roundtrip listed 6 equal 6 differs 0 pending 0` (both pond lots included) [verified, log]. The only FAIL was
`events not fired: ^ts3fixes: cloudedborn: kept lot=... spawns=[1-9]` (0 lines).

1. **Verdict: hollow repro.** The §17 path (script spawn on a still-born lot) needs EA's `WeatherStone.TrySpawnWeatherStone` to
   pick a born lot; it picks a random community lot, so in this run it landed on none. Nothing in the fix changed.
2. **Fix (ts3fixes.clouded-p2m-1204, harness only).** `CloudedBornCheck("spawn")` makes an object out of the world (WeatherStone,
   else a base-game fallback) and places it with `PlaceAtGoodLocation` near the first vacant born lot (never a household lot, none
   with a spawn already), logging `cloudedborn: spawn lot=0x.. class ..`. Repros `clouded-born-sv` / `-bp` call it after the
   pre-save `status left [1-9]` step: the save then holds a born lot with a spawn (manifest: foreign), the reload takes the -7
   path and must log `kept lot=.. spawns=[1-9]`, then page in `census=equal` (forbids `differs`, `foreign`, `twins=[1-9]` stay).
3. Queue `clouded-p2-rerun13-1204` (rerun12 + p2m + require `spawn lot=`). Dry-run clean, NOT RUN. Unproven: that the saved spawn
   survives the reload as the same object (the kept line and `roundtrip ... differs 0` decide).

## 21. rerun13 FAIL: p2m built without the switches (hollow)

`ts3fixes.clouded-p2m-1204` was built with plain `build-fixes.ts`, whose default tuning has `kCloudedBorn`/`kCloudedVacant` False (builds.json tuning showed it); the game log had no `settings on: ... kCloudedBorn` (833 on vs 835 in rerun12), nothing was marked (`status left 0 marks 0`), native `born open ... set=0`. Not a code bug: same source as p2l. Fix: `ts3fixes.clouded-p2n-1204` = `node tools/setup/build-fixes.ts --tag clouded-p2n-1204 --on kCloudedBorn,kCloudedVacant`, copy `build/ts3fixes-on-kCloudedBorn-kCloudedVacant.package`. The spawn op already uses `CreateObjectOutOfWorld` by name (no hard EP type reference). Queue `clouded-p2-rerun14-1204` (rerun13 + p2n). Dry-run clean, NOT RUN.

p2n also carries Dalexlol's (alexvixell35-stack) CldLog fix 73c7f4aa (cherry-picked as 608516b54; census lines reach ts3native.log), and the inputs `docs/data/clouded-hot-type-pins.csv` and `docs/data/rx6-createdsim-readers.csv` are copied from his PR #902 head (3feeff16d), PR not merged.

## 22. Rerun14: a native-only object kept one born lot back; the forced spawn was never in the world (2026-12-05, triage, static)

Logs: `probe-out/queue/clouded-p2-rerun14-1204-2026-12-04-sv-clouded-p2*` (+ `-1638-ts3native.log`, 3 NRaas ErrorTrap xml). FAIL 31.7 min:
`CloudedBornLeft` stayed 1 for 1200 s after the reload; `roundtrip` / `counters` (later steps) and `kept lot=` absent; forbid
`foreign lot=` 2 lines.

1. **Stuck lot is `0x0908001F397A8970`, not the spawn lot** [verified, log]: `foreign lot=0x0908001F397A8970 objects=2 classes
   WeatherStone` then `pagein ... why=fill rc=-7`, and no later page-in. It holds EA's own stone (live-mode entry after a save load
   spawns another one, §17.4). Native counts 2 objects, script sees 1: `KeepBeside` wants them equal, so every retry (5 s doubling
   to 5 min) stayed -7, silently (the foreign line logs once). Same pattern as rerun9 game 2 (`objects=2 classes WeatherStone`,
   also stuck at left 1). What the native-only object is: [inferred] something tied to the stone (the spawn lot read native 3 /
   script 2, stone + pond, and dropped both together); not verified.
2. **The forced spawn was out of the world** [verified, EA script + log]: EA's `GlobalFunctions.PlaceAtGoodLocation` only sets
   position and facing; `TrySpawnWeatherStone` calls `AddToWorld` itself, the §20 spawn op did not. The saved stone on
   `0x0908001D2809F2B0` came back out of the world; NRaas ErrorTrap logged `Out of World Object Found 2: ...WeatherStone` and
   destroyed it ~13 s after the reload, after which that lot paged in `census=equal` with nothing to keep, so no `kept` line.
3. **Fix (ts3fixes.clouded-p2o-1204)**. (a) `CloudedCore.KeepBeside(.., retry)` (api 6): the first try stays exact (a native
   object before its script init keeps -7); on a retry, after the 5 s backoff, a native object script still does not see is no
   layer object either (the layer of a still-born lot was never loaded, §19.3), so it stays beside the layer like a spawn:
   `Mark` 5 with the whole remaining native count, `kept lot=.. spawns=N hidden=M`. Script seeing more than native still refuses.
   (b) The check and the round trip leave kept spawns and the `hidden` count out (`sCbKept` / `sCbHidden` now live for the world
   session, cleared at world load, so `roundtrip` does not count the stone as lot content). Hidden objects are counted as they
   were at the page-in: one that later disappears reads `differs` (fails closed). (c) `foreign lot=` logs only on a refused
   retry (the first try is expected to refuse while init is pending). (d) Spawn op: `AddToWorld` after placement, destroyed when
   not in the world. Household lots return -7 before any of this (unchanged).
4. **Tests.** cloudedcensus selftest: retry cases (native 2 / stone 1, stone + pond + hidden, script > native refuses); mutations
   `retry` ignored (strict) and `>=` always each FAIL. Queue `clouded-p2-rerun15-1204` = rerun14 with p2o; regex cases for the
   `kept ... hidden=` line and the real rerun14 foreign line. Unproven: the identity of the native-only object, and that the
   rerun15 spawn survives the reload in the world (the kept line decides).

## 23. Bridgeport: which rule holds every lot (2026-12-05, static, from rerun5's mark)

Evidence: `probe-out/queue/clouded-p2-rerun5-1204-2026-12-04-bp-clouded-p2-1101-ts3native.log` (this worktree), new game,
`kCloudedVacant` on, O1 (MailCarrier/Newspaper default) already fixed. Its `mark blockers` line counts **every** failing rule per
lot; the 40 `refused lot=` lines give all rules and pins per lot for 40 of the 82 non-world lots. The line was 471 chars and
`DiagLine` keeps 470 (`UserDiag.cs`), so the `sole blocker` tail and the urnstone count were cut: fixed below. Dalexlol's census
(PR #877, older head before O1, after 3-10 min of play, first reason only: BP 39 Sim on lot / 32 role-situation-service) is
consistent: his role-situation-service lots are the O1 default answer, his extra "Sim on the lot" lots are visitors after Play.

| Rule (every failing rule, BP 83 lots) | Lots | First reason | Verdict |
|---|---|---|---|
| world lot | 1 | 1 | (a) stays |
| a Sim is on the lot (NPC residents at home at the mark) | 24 | 24 | (a) now, (c) far-Sim |
| a Sim refers to the lot (an NPC's `LotHome`) | 31 | 7 | (a) now, (c) far-Sim: the same 31 homes |
| residential, occupied (`vacant-later` lifts only unoccupied) | 31 | 0 | (a) now, (c) far-Sim |
| a household lives here | 31 | 0 | (a) now, (c) far-Sim |
| purchasable venue type (rule 14) | 17 | 17 | later: real-estate page-in exists (§9 pre-hooks); every venue also holds pins, so lifting it alone gains 0 |
| pinned object | 76 | 28 | per class below |
| no objects | 4 | 4 | nothing to gain |
| marked, then ensure-only (§13.2) | 2 | - | nothing to gain |

Pin classes (lots holding one): `IHasWorldBuilderData` 72, `Counter` 54, `Bed` 43, `ParkingSpace` 39, `TV` 37,
`ElevatorInterior` 36, `BuildableShell` 33, rabbit hole 19, `ObjectSpawner` 18, `Piano` 17 (now any `IRoleGiver`, p2o), `Vehicle`
8, `Crib` 3, `DigitalFishTank` 3, urnstone (count cut). Of the 40 logged lots, 15 are held by pins only: 9 by a rabbit hole (stays:
(a)), 5 by `IHasWorldBuilderData` + `Counter`/`Bed`/`TV`/`ParkingSpace` (+ `ElevatorInterior`/`BuildableShell` on apartments;
furnished vacant homes), 1 by `IHasWorldBuilderData` alone (14 objects).

**No exact one-line bug like O1 in Bridgeport.** Every remaining holder is a real world-start fixup, a Sim, or a venue.

**`IHasWorldBuilderData` (72 lots) is the widest pin, and it is replayable** [verified, decompiled
`Sims3GameplaySystems/.../WorldBuilderUtil/WorldBuilderData.cs` `StartupBegin` / `StartupComplete` / `GetWorldBuilderDataObject`]:
`CommonDoor`, `LightGameObject`, `Stairs`, `Pool` and 50 other classes implement it. At world start, if any `WorldBuilderDataObject`
exists, EA calls `LoadWorldBuilderData()` on every such object, then destroys every `WorldBuilderDataObject`. The data lookup is
per lot (the data object on the object's own `LotCurrent`), but the call is not a no-op without data: a door gets
`SetLockType(Anybody)`, a light `SwitchLightInternal(true)`, stairs `SetHiddenState()`. Exact replay at page-in (O3, not built):
record `HasData` at the born load's `StartupComplete`; on page-in apply `StartupBegin`'s per-lot steps to the lot's data objects
(destroy empty, destroy all when more than one, replace wrong instances), set the read mode with fresh caches, call
`LoadWorldBuilderData()` on the lot's objects (key remap cleared after each), destroy the lot's data objects, restore the mode;
the mark census must then leave out `WorldBuilderDataObject` (it is gone at the mark, present at page-in). Gain in BP alone:
~1 lot of 40 logged; with `Counter`/`Bed`/`TV`/`ParkingSpace` replays ~5 more (furnished vacant homes).

**Needs far-Sim (c):** the 31 NPC homes (Sim on lot, `LotHome` refers, occupied, household lives here: one cause, four rules).
**Needs P6 replays (O3), in gain order:** `IHasWorldBuilderData` (above), then `Counter`, `Bed`, `TV`, `ParkingSpace`,
`ElevatorInterior` / `BuildableShell` (apartments). **Stays (a):** world lot, rabbit holes, urnstones, household and near lots.

Built: `ts3fixes.clouded-p2p-1205` (commit a277d5022, `--on kCloudedBorn,kCloudedVacant`, read back True/True in builds.json):
`CloudedCore.DiagPieces` splits a mark line longer than 470 chars into `+ ` pieces, so `sole blocker` reaches ts3native.log;
every refused lot is logged (cap 40 -> 160). Diagnostics only. Selftest cloudedcensus 4 cases; mutation (tail loop dropped) 2 FAIL.
Repro `clouded-born-ip` = `clouded-born-bp` on `IslaParadiso.world`. Queue `clouded-bp-rerun1-1205` (NOT RUN): bp job = rerun15's
rules on Bridgeport (expected FAIL at `marks [1-9]`; wanted: the full per-lot table on the current pins), ip job = the second-world
candidate (needs marks >= 1 and the rerun15 round trip). Unproven: Isla Paradiso marks > 0 (Dalexlol's 0 was before O1;
houseboats, resorts and role givers may hold it too), and `load_world IslaParadiso.world` by name [inferred, like Bridgeport.world].
If IP marks 0 too, the second world needs the `IHasWorldBuilderData` replay first.

## 26. Isla Paradiso and Bridgeport: per-lot reason tables (2026-12-05, static, from `clouded-bp-rerun1-1205`)

Evidence: `probe-out/queue/clouded-bp-rerun1-1205-2026-12-04-{bp,ip}-clouded-p2-*-ts3native.log` (this worktree), build
`ts3fixes.clouded-p2p-1205`, every refused lot logged with all rules and pins. Both worlds: `hold left 0`. Counted [verified].

| | Bridgeport | Isla Paradiso |
|---|---|---|
| refused lots logged | 80 | 103 |
| NPC homes (Sim on lot / `LotHome` / occupied / household; one cause) | 31 | 27 |
| apartment or tomb shell only (no Sim) | 5 (+8 with venue) | 0 |
| purchasable venue (+ pins) | 17 | 16 |
| no objects | 4 | 4 |
| **pins only** | 23 | 56 |
| pins only, no rabbit hole (liftable by replays) | 10 | 47 |

IP pins-only lots by pin set: `ObjectSpawner`+wb 9, `MooringPost`+wb 8, `MooringPost`+`ParkingSpace`+wb 8, `Bed`+`Counter`+`TV`+wb 7,
rabbit hole+wb 6 (+1 rabbit hole alone, +1 `BikeRack`, +1 `ParkingSpace`), wb alone 6, `Bed`+`Counter`+wb 3, `Counter`+wb 2,
`Bed`+wb 1, `Bed`/`Counter`/`ParkingSpace`/`TV`/`Vehicle`+wb 1, `Bed`/`Counter`/`ParkingSpace`/`TV`+wb 1, `ParkingSpace`+wb 1
(wb = `IHasWorldBuilderData`). BP pins-only without a rabbit hole: `Bed`+`Counter`+`ParkingSpace`+`TV`+wb 5 (one + `ObjectSpawner`,
one + role giver), wb alone 2, `ParkingSpace`+wb 1 (+ the rabbit-hole lots, which stay).

**Expected marks with §27** [inferred, mark rules unchanged otherwise]: IP up to 46 (47 minus the `Vehicle` lot), BP up to 8
(10 minus the role-giver lot; the `ObjectSpawner` lot counts). Lots still go through the ensure-only and no-count filters.

## 27. Pin lever: exact page-in replay of EA's world-start fixups (2026-12-05, built, not run)

Static basis [verified, decompiled Sims3GameplaySystems / Sims3GameplayObjects, initializer order from EA's post-world initializer
list as reproduced by NRaas `OriginalPostWorldInitializers.xml`]. World-builder data (`WorldBuilderData`): `StartupBegin` (first
initializer) destroys empty data objects, all of a lot's when it holds more than one, replaces wrong instances, sets mode Read;
readers in that window: `DonatableComponent` / `TreasureComponent` / `TombObjectData` statics (keyed by the data, so only lots
with data objects), `TombRoomManager` (all `TombRoomMarker`s; still a pin), `AdventureComponent` (every object); `StartupComplete`
(last initializer): if `HasData` (any data object left anywhere) calls `LoadWorldBuilderData()` on every `IHasWorldBuilderData`
(54 classes; per-object data lookup by the object's `LotCurrent`; without data a door gets `SetLockType(Anybody)`, a light its
default on, stairs `SetHiddenState`), clears the key remap after each, mode None, caches dropped, destroys every data object, runs
and clears `PostLoadWorldBuilderData`. No consumer outside these reads the data (grep of every `WorldBuilderData.Get*` caller).
Per-class fixups: `Bed.PostLoadFixup` (end table in a bed slot unparented to the slot), `Counter.PostWorldLoadFixup` (sink in the
food-prep slot moved to the sink slot), `ParkingSpace.PostWorldLoadFixup` (parked vehicle reserved), `MooringPost.PostWorldLoadFixup`
(boat reserved, idle, tether, water footprint; no boat: footprint off), `TV.PostWorldInit` (EP4: a TV on the home-movie channel
replays it), `ObjectSpawner` statics (no-ops unless vacation pre-spawn or spawner warnings). All per-object, so restricting to the
paged lot's objects gives the same result for them; each is idempotent on a fresh object (one-shot state moves).

Built (`CloudedReplay.cs`, `CloudedCore.PinLifted`, `CloudedCensus.CldPinOf`, `CloudedBorn` mark + checks; native `clouded.cpp`):
- Hook `WorldBuilderData.StartupComplete` (read only, only with `cloudedborn` on): records `HasData` before EA's body.
- Mark: pins `world builder data` (only when `HasData` was seen and not edit-in-game), `Counter`, `Bed`, `TV`, `ParkingSpace`,
  `MooringPost`, `ObjectSpawner` (only on a non-vacation, non-future world without spawner warnings) are not pins for the
  cloudedborn mark; every other caller keeps them. Each row gets flag 8 when the mark load had `HasData`; native keeps bit 8
  (was masked to 2). Subclass names on the pin list (`Crib`, `BarProfessional`, ...) still pin.
- Page-in, after script init and before the census check (one pass later): EA's steps in EA's order on the lot's objects only:
  Bed, Counter, ParkingSpace, MooringPost, world-builder data (StartupBegin per lot; with flag 8: mode Read + fresh caches, the
  data-keyed statics (only when no other lot's data object exists), AdventureComponent per object, `LoadWorldBuilderData` per
  `IHasWorldBuilderData` with remap cleared, mode restored, new `PostLoadWorldBuilderData` subscribers run once), destroy the
  lot's data objects (always, as EA does), TV (EP4). One synchronous call, no yield: nothing else reads in the window.
- Household: only lots the mark found cloudable (no household, no Sim, no refs); a move-in pages in before EA reads the lot. No Sim
  is touched; results equal vanilla's world-start state. Known non-exact: `FuturisticWall` picks a random theme (random-equal,
  like the random fruit of §16); spawner alarm phase starts at page-in (random spawns, [inferred] equal in distribution).
- Not lifted: rabbit hole, urnstone, role giver, `Vehicle`, `BikeRack`, `TombRoomMarker`, `ElevatorInterior`/`BuildableShell`,
  NPC homes (far-Sim), venues.

Selftest cloudedcensus +5 checks (`PinLifted`, flag bits); mutation (world builder lifted without `HasData`) 2 FAIL. Native selftest
+1 block (mark keeps bits 2|8 only). Not yet done (handoff): native build + ts3fixes registration, queue `clouded-bp-rerun2-1205`. Built 2026-12-05: native.clouded-p2h-1205 (selftest ok, sha ca6d2cde28e2), ts3fixes.clouded-p2q-1205 (kCloudedBorn, kCloudedVacant True), queue `clouded-bp-rerun2-1205` (bp + ip, marks >= 1 on both, replay read-back and no-threw regexes), NOT RUN. cloudedcensus run.ts also pins the replay step order by source text (mutation: dropping the door/light LoadWorldBuilderData step FAILs).

## 28. Rerun2 marked 0 on both worlds: the mark ran before EA's world-start steps (2026-12-05, triage, static)

`clouded-bp-rerun2-1205` (native.clouded-p2h-1205 + ts3fixes.clouded-p2q-1205, switches read back on: `ts3fixes: settings on: ...
kCloudedBorn, kCloudedVacant`): `clouded: born mark-written lots=0` and `cloudedborn: hold left 0` on Bridgeport and Isla Paradiso.
The per-lot `refused` lines still list `pins: world builder data`; the mark summary still counts it (IP `pin world builder data 49`,
`pin rabbit hole 7`; BP sole-pin lots unchanged from §26). Counter/Bed/TV pins no longer show: those lifts are unconditional.
The read-back `cloudedborn: mark replays world-builder data ...` had 0 lines: it went only to the 40-line ring, not ts3native.log.

Cause [verified, decompiled Sims3GameplaySystems]: the mark ran from `World.OnWorldLoadFinishedEventHandler`. EA's own handler
there (`ToInWorldState.OnWorldLoadFinished`) only queues the scene-ready task that later enters `InWorldState`, whose `Startup`
runs the `PostWorldInitializers` (`WorldBuilderData.StartupBegin` first, `StartupComplete` last). So at mark time the
StartupComplete hook had not run, `sCbWbData` was -1 and `CloudedCore.PinLifted("world builder data", false, ...)` kept the pin on
every load. Our bug: the lift was wired, but read a value set later than its only reader.

Fix (ts3fixes.clouded-p2r-1205, commit 6443aaaee): the world-loaded handler only flags the mark (`sCbMarkPending`, cleared on quit);
`WbCompleteHook` reads `HasData`, runs EA's body, then runs the mark. The mark now records each lot after every world-start fixup
(data objects destroyed, LoadWorldBuilderData applied), the same state the §27 page-in replay rebuilds, so the class check compares
like with like. The read-back line also goes to ts3native.log. Rules and household exemptions unchanged. Selftest cloudedcensus:
mark-timing source check (HasData, then EA body, then mark; no mark in CbWorldLoaded); mutation (mark back in the world-loaded
handler) FAILs. Queue `clouded-bp-rerun3-1205` (bp + ip), dry-run clean. Expected [inferred, §26/§27]: BP up to 8 lots, IP up to
46 (lots held only by world-builder data); lots that also hold a rabbit hole, role giver, vehicle or NPC home stay refused.
Isla Paradiso's ErrorTrap ScriptError (destroyed doors found) is a correction log with 0 lots clouded: not ours.

## 30. IP rerun3: born docks held houseboat hulls; replayed data objects read as extra; kept Stairs twins (2026-12-05, triage, static)

(§29 is reserved for re-cloud.) `clouded-bp-rerun3-1205` job `ip-clouded-p2r` (native.clouded-p2h-1205 + ts3fixes.clouded-p2r-1205,
switches read back on): mark 42 lots, born load hold 26, spawn `lot=0x08F300546D514270 class WeatherStone`, save mid-fill
(`manifest-written lots=25`), reload (`manifest-read lots=25 of 25`), fill to `left=2`, then `CloudedBornLeft` stayed 2 for 1200 s.

1. **The 2 pending lots are Isla Paradiso docks holding a houseboat hull** [verified, log + decompiled `Houseboat` / `Gangway`].
   `pagein lot=0x08F300536B484D30 why=fill rc=-7` and `0x08F3005353628460 ... rc=-7`, then `foreign lot=0x08F300536B484D30
   objects=1 classes Stairs,HouseboatSmall` / `... 8460 objects=1 classes Stairs,HouseboatLarge`: native sees 1 object, script 2,
   so `KeepBeside` (script seeing more than native refuses, §22) keeps -7 on every backoff retry. Both were marked with
   `Gangway,Houseboat*,MooringPostWater` classes; the p2r `MooringPost` lift (§27) let every IP dock be born (18 docks, 10 with a
   houseboat). `Houseboat` (`ICanExistNotOnLot`, `IHasWorldBuilderData`) is the hull of a houseboat lot: its world-builder data binds
   it to its houseboat lot (`HouseboatLotId`) and to the dock's `Gangway` (`PortGangwayId`). The 10 refused `houseboat` lots (6 with
   a household) are the hulls' lots, so a born dock leaves a loaded (household) houseboat lot without its hull, or with a hull and no
   gangway port. How 2 hulls reached the save while their docks were born is [inferred, not traced]: not needed for the fix.
2. **GoHome route failures**: 36 `routefail autonomyfailcooldown: <NPC>, GoHome on Lot ...` lines, all in the reloaded session
   (load #3), 8 Sims of 5 families; the 40 most recent IP logs without clouded have 0-1. [inferred] houseboat households whose hull
   or gangway sat on a born dock (no port to walk home through). NPC homes were not born (every lot with a household is refused).
   No mark bug for homes; the dock pin covers it.
3. **Every play-flow check read `diff extra WorldBuilderData+WorldBuilderDataObject`** (IP 16, BP 5) at `passes=6`, while the
   checks that came at `passes=61` read `diff none`: the replay destroys the lot's data objects (§27, as EA does), and the destroyed
   object leaves the lot list some passes later than the one-pass gap. Our bug (check timing).
4. **Open, not fixed: kept `Stairs` twins.** Every page-in of a lot with stairs logs `kept lot=.. spawns=N classes Stairs` (a
   `Stairs` object exists on the born lot before its page-in, in the born new game too), the layer brings its own, and the check
   reads `kept-settle .. twins=1` -> `differs` (IP 19 `diff none` + twins, BP 6). Who makes the pre-page-in stairs (lot
   architecture load vs script) is not known; the next step is static RE of the `Stairs` create path. rerun5 forbids `twins=[1-9]`,
   so it stays FAIL on this until fixed.

Fix (ts3fixes.clouded-p2t-1205, `CloudedCore` api 7): (1) `Houseboat` and `Gangway` are pin classes (base-type walk, so
`HouseboatSmall/Medium/Large`), never lifted; IP docks stay loaded (expected mark ~42 -> ~24 lots [inferred]). (3)
`CloudedCore.CheckAfterReplay`: after the replay `CbRunChecks` waits until the lot lists no `WorldBuilderDataObject`, capped at
2 x `kCheckMaxPasses` (then checked, fails closed). Household rules unchanged (household lots never born). Selftest cloudedcensus
+6 checks + a source check (replay, wait, finish order); mutations (Gangway pin dropped, wait always true, wait line removed) each
FAIL. Harness: BP and IP jobs no longer require the SV-only lots `0x0908001FDB5CDC40` / `0xF57B0023FE0B9190` (rerun3 listed them
in the FAIL). Queues `clouded-bp-rerun5-1205` (bp + ip) and `clouded-p2-rerun18-1205` (sv), NOT RUN.

## 31. Stairs (and Pool) twins: the lot load's build managers make them on a born lot (2026-12-05, static + logs, built, not run)

Evidence: `probe-out/queue/clouded-bp-rerun3-1205-*-ts3native.log` (BP, IP) and `clouded-p2-rerun16-1205-*-sv-clouded-p2-2038-ts3native.log`
(SV, 17 marked lots, round trip `equal 6 differs 11`).

1. **The pre-page-in objects are architecture objects, not script spawns** [verified, logs]: every `kept` line over the three
   worlds lists only `Stairs` (BP+IP 29 lots, SV 9), `Pool` (1 each) and the forced `WeatherStone` (2). A lot marked with
   `Stairsx3` (vanilla count 119) reads `pagein-native ... objects=123 vanilla=119` right after the page-in with `kept ... Stairsx3,Pool`:
   the layer brought its full 119 including its own 3 Stairs and Pool, so the 4 pre-existing ones are additions. In a vanilla load
   the count is 119, so whatever creates them does not run when the layer brought them. SV round trip: every listed `differs` lot
   reads `objects now/vanilla` + exactly its kept `Stairs` count (e.g. `0x6C11001AF257C5D0` 180/175 with `Stairsx5`); after the
   reload the kept list is gone (cleared at world load) and the saved twins count as lot content. SV does have stairs lots (7).
2. **Who makes them** [verified for the call order, inferred for the Stairs creator]: `Lot_FinishLoad 0xACF170` runs
   `Lot_LoadObjectLayer 0xACE0D0` (our born skip is its slot +0x24 call) and then, still in the lot load, the per-lot managers:
   `+0x298 0xB552B0` (partition / rooms), `+0x2D8 0xC09FC0`, `+0x2BC 0xB6E4F0 -> 0xB6D8F0` (pool manager: `Lot/PoolManager/existingPoolObjects`,
   creates `PoolHelper` / `PoolLadder` objects), `+0x2C0 0xB587D0 -> 0xB57F20` (platform manager: `existingPlatformObjects`; per
   record looks the stored object up and creates one when the lookup fails), `+0x2E4`, then `+0x2C8 0xB675F0` (pond manager). The
   managers keep a record per architecture element and create the object when it is missing, so with the layer skipped they make
   fresh Stairs / Pool objects; the page-in calls only slot +0x24 and does not rerun them, so the layer's copies are extra. Which
   manager makes `Stairs` (the modular stairs data) was not pinned (REA was down; headless decompile of the five managers only):
   [inferred] the same create-if-missing pattern, by the count evidence in 1. Not a WorldBuilderData step and not EA script: the
   objects exist before script init of the layer and in the born new game before any world-start initializer could add them.
3. **Which copy stays** [inferred]: the pre-existing object is the one the manager's record now points to (it made it), so it is
   kept; the layer's copy at the same spot is the duplicate. Destroying the pre-existing one instead would leave the record on a
   dead object (the manager does not run again).

Fix (ts3fixes.clouded-p2u-1205, `CloudedCore` api 8): `CbClearEnsure` no longer treats `Stairs` / `Pool` (`is` checks) as kept
spawns: they are lot content (counted, census, never moved by `CbSettleKept`), recorded per lot (`arch lot=.. objects=N` line).
`CbRunChecks`, before the replay: `CbDropArchTwins` pairs each pre-existing object with one layer object of the same class at the
same spot (`CloudedCore.ArchTwins`: x/y/z within 0.05 m, same level, each pairs once) and destroys the layer copy (`arch-twins
lot=.. arch=N layer=M dropped=D busy=B`); the check then waits until the dropped copies left the lot (same wait as the data
objects). An unpaired or in-use copy stays and the check reads `differs` (fails closed); the lot is never a household's (the mark
refuses those; the drop checks `Household == null` again). Selftest cloudedcensus +6 `ArchTwins` cases + a source check (drop
before the replay, wait, architecture objects not kept); mutations (pair-once dropped, 1 m tolerance) FAIL. Queues
`clouded-bp-rerun6-1205` (bp + ip) and `clouded-p2-rerun19-1205` (sv) = rerun5 / rerun18 on p2u (native p2h unchanged): require
one `arch-twins ... dropped>=1 busy=0` line, forbid `busy>=1`; the twins, differs and round-trip `differs [1-9]` forbids stay. NOT RUN.

## 33. Rerun19: the stone lot's hidden object left after the page-in; hidden objects counted as they are now (2026-12-05, triage, static)

Logs: `probe-out/queue/clouded-p2-rerun19-1205-2026-12-04-sv-clouded-p2*` (`-2113-ts3native.log`). FAIL on one step only:
`roundtrip listed 17 equal 16 differs 1 pending 0 [0x0908001F397A8970 objects 15/16 census ab3f6ad7/ab3f6ad7]`. The §31 fix
held (10 `arch-twins` lines, no `busy>=1`, no `differs` at any page-in). (§32 is the re-cloud lane's.)

1. **The lot is exact; the count rule was not** [verified, log arithmetic]. Vanilla (mark, game 1): `marked lot=0x0908001F397A8970
   objects=16 random=10` and the listed classes sum to 16, so native minus fruit equals what script sees: no native-only object
   in vanilla. After the reload (game 3) the lot was still born: `kept lot=.. spawns=1 hidden=2 classes WeatherStone` (the forced
   stone from game 2 + 2 native-only objects), the page-in read `objects=16 vanilla=16 census=equal`, and the round trip a few
   seconds later `15/16` with the census still equal. `CbState` counts `native - fruit - kept - hidden` with `hidden` fixed at the
   page-in, and the class census (everything script sees) did not change, so the drop of one is a native-only object that went
   away: 2 then 1. The other stone lot (`0x090800218A79BDF0`, `spawns=1 hidden=1`) stayed equal, as did rerun14's stone lot
   (native 2 / script 1): one native-only object rides with a stone [inferred], the second one on this lot was transient. What
   it is: [inferred, not verified] EA's own stone of this live-mode entry (§17.4: `sInstance` is not set on load, so live mode
   spawns another stone) seen natively while `TrySpawnWeatherStone` placed it before it was added to the world or moved on.
   Neither copy is lot content (vanilla has none), so nothing was lost.
2. **Fix (ts3fixes.clouded-p2v-1205, `CloudedCore` api 9)**: `CloudedCore.HiddenNow(atPageIn, native, visible)` = the native-only
   objects as the lot holds them now (native count minus every non-Sim object script sees), never more than at the page-in.
   `CbState` (page-in check and round trip) subtracts that instead of the snapshot. Fails closed both ways: a native-only object
   that appears after the page-in is not subtracted (count differs); one script sees more than native subtracts none. Lots
   without a page-in hidden count (every lot but kept ones) are unchanged; household lots are never born (unchanged).
3. **Tests**: cloudedcensus +6 `HiddenNow` cases (the rerun19 numbers read 16/16) and a source check that `CbState` uses it;
   mutations (snapshot only, `Max` instead of `Min`, no cap) each FAIL. Queues `clouded-p2-rerun20-1205` (SV) and
   `clouded-bp-rerun7-1205` (BP + IP) = rerun19 / rerun6 repinned to p2v (native p2h unchanged). Unproven: the identity of the
   native-only objects (a native lot-object dump would name them), and BP/IP on p2u/p2v (rerun6 had not run at this writing). NOT RUN.

## 34. Rerun6 bp: the harness spawn skipped the only born lot as "has spawn" (2026-12-05, triage, built, not run)

Evidence: `probe-out/queue/clouded-bp-rerun6-1205-2026-12-04-bp-clouded-p2u-2130-ts3native.log` (p2u). `hold left 3` is unchanged
from rerun3; after npcpick and the fill 2, then 1 lot was born (forced 7), so the count is not a regression. The step failed:
`spawn none placed (born 1) skips F5900032D8AD2250 has spawn` for 300 s. That lot was marked with `Stairsx6,PlantHedge,...` (15 objects),
and `CbSpawns` counts every object that is no placeholder or pond, Stairs included; since §31 architecture is lot content, not a spawn.
No `kept` or `foreign` line names the lot, so the answer came from architecture or lot objects, not a script spawn [inferred: the
objects' classes were not logged].
**Fix (ts3fixes.clouded-p2w-1205, `--on kCloudedBorn,kCloudedVacant`, builds.json read-back True/True):** `CbForceSpawn` ignores
`CbArchObj` objects; a lot that holds a real script spawn answers `spawn lot=0x... class <X> existing left N` (the kept path is
exercised by that object, and `kept lot= spawns=[1-9]` still has to fire in the log); otherwise it places the stone as before.
Household lots stay skipped. Regex unchanged (it already matches); a regexCase for the `existing` line was added.
Queue `clouded-bp-rerun8-1205` (BP + IP, NOT RUN). IP job of rerun6 was still running at write time (not read).

## 35. IP rerun6: two round-trip lots; one is §33's case, one names no class (2026-12-05, triage, diag build, not run)

Evidence: `probe-out/queue/clouded-bp-rerun6-1205-2026-12-04-ip-clouded-p2u-2142-ts3native.log` (native p2h + ts3fixes p2u, switches
read back on). Every step passed but the round trip: `roundtrip listed 24 equal 22 differs 2 pending 0 [0x08F3005343EB3F30 objects
113/105 census 9cb15388/22dd2f18; 0x08F30052956C2A80 objects 56/57 census 29a6b994/29a6b994]`.

1. **`0x08F30052956C2A80` (56/57, census equal) is the §33 case, fixed in p2v** [verified, log arithmetic]. The stone lot paged in
   again after the reload (game 3): `kept lot=.. spawns=1 hidden=2 classes WeatherStone`, `pagein-native .. objects=61 vanilla=57`,
   `kept-settle .. moved=0 stuck=1 twins=0`, `pagein .. why=fill rc=0 .. census=equal`; the round trip read 56 = native 59 - stone 1
   - hidden 2 (p2u's page-in snapshot). Script then saw 58 non-Sim objects, so `HiddenNow(2, 59, 58)` = 1 and the count is 57:
   equal. No new code.
2. **`0x08F3005343EB3F30` (113/105, census differs): the extra classes are not in the log** [verified that they cannot be read;
   cause inferred]. The lot (vacant residential, 2 stories, a `StaircaseSpiralClassic`, `Stairsx2`) paged in at the start of game 2
   (`why=play flow`): `arch lot=.. objects=2 classes Stairsx2`, `pagein-native .. objects=108 vanilla=105`, `arch-twins .. arch=2
   layer=5 dropped=2 busy=0`, then `differs .. objects=106/105 .. diff extra WorldBuilderData+WorldBuilderDataObject` at
   `passes=120` (the §30 wait cap, as on 11 other lots that round-tripped equal). Nothing names it in game 3: the round trip prints
   counts and hashes only, the mark's class list was dropped after the page-in check, and the 470-char log cap cut the class
   lists. Two facts point at the twin drop: `layer=5` against a vanilla `Stairsx2` (3 layer `Stairs` without a pre-existing twin;
   the other spiral lot `0x08F30052D7B71A60` read `arch=3 layer=4`) and the lot being the only paged-in one that differs.
   `StaircaseSpiral*` derives from `GameObject`, not `Stairs` (no architecture class here). [inferred, docs/51 I-660-16] the
   unpaired layer `Stairs` ride into the save and come back with copies on the reload; spawner products, a household move-in and
   data objects are not ruled out. No exact fix without the class names (a guess could hide a real difference).
3. **Diag build (ts3fixes.clouded-p2x-1205, commit 5b9eeed06, `--on kCloudedBorn,kCloudedVacant`, builds.json read-back
   true/true)**, no behaviour change: the mark's classes stay for the session (cleared at the next mark); `CbRoundTrip` logs
   `roundtrip-diff lot=0x.. objects a/b diff <ClassDiff>` per differing lot; `arch-twins` appends `unpaired <Class@L<level>>` for
   layer copies with no pre-existing twin. Selftest cloudedcensus source check; mutation (the page-in `Remove` back) FAILs. Queues
   `clouded-bp-rerun9-1205` (BP + IP) and `clouded-p2-rerun21-1205` (SV) = rerun8 / rerun20 on p2x (native p2h unchanged), dry-run
   clean. NOT RUN. Next: if rerun9 ip names `Stairs`, find which manager owns stairs records (§31.2) and pair by record, not by spot.

## 36. Re-cloud on demand (2026-12-04, design + RC1 core, static; NOT RUN)

Rodney 2026-12-04 (memory `recloud-on-demand`, Atlas docs/071): a loaded lot can be paged back out under fog and page in on
approach like a born lot. Difference from a born lot: the page is the lot's **current** state (player and NPC changes), so it
comes from a page file, never from the world file. Branch `feature/recloud-1204` (from `bugfix/clouded-born-mark-1204` 20c6218b1).

### 36.1 Reuse: Atlas P1 page-out is the code, moved here (option a, §3)

Atlas P1 (Atlas `native/atlas/pagedlots.cpp` `OutBegin` :413 / `OutWrite` :463 / `In` :584, `mods/atlas/src/PagedLots.cs`
`Out` :1152, `Seed` :1259, `PageMarshaler` :341, `Drop` :1317, `Detach` / `Reattach` :1093-1150, `Verify` :1622, `PageSetCore.cs`)
is the only page-out implementation. It moves into ts3native `clouded.cpp` + ts3fixes the way born.inl did (§9): Modernization
owns it, Atlas calls it through `ts3native_clouded` and deletes its copy. Nothing is rewritten [verified, Atlas origin/main b7cbf13].

What EA's own path offers [verified in Atlas code + docs/016; addresses Steam 1.67]:
- **Write**: EA's per-lot object-layer save, the lot vtable slot `+0x28` (`0xC6F520`, the inverse of the `+0x24` load the born
  page-in uses), into a fresh DBPF package (`0x4A8F70`) with a writer set (`0x7D3F70`, mode `0x936DB0(set, 0)` = per-lot tables),
  script save cycle `0x94ED90` (managed `BeginSaveObjects`), resource table `0x7D6710` in group `0x00F0B54D` keyed by lot id.
  `lot+0x75` cleared so no group record is written (docs/016 §6.4). This is the same serializer EA's travel / save writer calls per lot.
- **Read**: the exact page-in this branch already runs for born lots (`ClPageInImpl`: context, set, table `0x7D71C0`, slot `+0x24`,
  names `0xC71740`, scene add `0xAC1130`), with the page file as the package instead of the world file.
- **Destroy**: managed `GameObject.Destroy` per object (EA's own teardown removes autonomy entries, broadcasters, effects, alarms,
  routing footprints and the object from the lot's lists, as a lot reset does).

### 36.2 Holder checklist for page-out

| Holder | Handling | Source |
|---|---|---|
| Lot objects (native lot vector) | written by `+0x28`, destroyed by `Destroy`, vector must read 0 after | P1 `OutWrite`, `Drop` |
| Terrain ponds (`LotPond`) | kept beside the page (made outside the layer, §16); counted in the census as for born lots | §16, `CloudedCore.KeepBeside` |
| Script spawns / `EnsureLotObjects` placeholders | page includes them (they are current state); after the drop `EnsureLotObjects` may re-add placeholders: the -7 path (`CbClearEnsure`) destroys them before page-in, as born | §13, §17 |
| Inventories (object inventories on the lot) | P1 page set: contents of an inventory on the lot ride in the page; a lot object in a **Sim's** inventory is never paged (refused per object) | `PageSetCore.cs`, P1 rerun1 169 vs 167 |
| Slotted children / parent chains | `Detach` before write, `Reattach` after page-in (kept slotted objects outside the lot) | `Detach` / `Reattach` |
| Script fields of outside objects referencing lot objects | instance-field walk after the drop (`Dangling`): any outside reference to a paged object = re-cloud must not have run; refused before the out by `SimRefers` / `ScriptRefers` and the per-object scan | `Verify` :1673 |
| Script statics referencing lot objects / outside objects referenced by lot objects | tokens: `Seed` puts every outside object, Sim, SimDescription, household and static in EA's writer `mVisited`, `PageMarshaler` answers them as tokens and resolves them at page-in; an unresolved token fails the page-in | `Seed`, `PageMarshaler` |
| Routing footprints, effects, broadcasters, alarms, autonomy lists | EA `Destroy` removes, EA load (`OnStartup` / `PostLoad`) re-adds | docs/007 :166 [verified Atlas] |
| Static `ReactionBroadcasterParams` | **open**: copied, not tokenised (Atlas docs/020 §7) | design question D2 |
| Script message scope (`0x7D2DB0`, `0xB22B00`) | **open**: not mirrored (Atlas docs/020 §7) | design question D2 |
| World-lot tree | the lot shell stays (only its object layer goes); `ClFindLot` walks it | `ClFindLot` |
| Sims' references (interactions, routes, home lot, roles, situations, services) | never re-cloud (21.4); NPC homes are refused by "a Sim refers to the lot" until far-Sim | `CloudedCore.RecloudDecide` |
| Imposter dirty byte `lot+0xBA` | saved and restored around the out and every save (`ClSavePre` already covers set lots) | P1 `Imposter`, §4 |

### 36.3 Page file and the save path

- **Name**: `ts3native\lw\clouded\<world key>\<game guid>\page.<lot id 16 hex>.<generation 8 hex>.pkg` (+ the Atlas 64-byte
  `PageHeader` 'ATLP' v1 sidecar `.hdr`: lot, generation, world hash, game guid, sim ticks, link stamp, length, CRC-32, object
  count, census hash). Pages are immutable: a new generation per re-cloud.
- **Keyed like the born manifest**: by game guid, beside `born.<ticks>.txt` in the same folder. Save-as and rename keep the guid,
  so the page follows the game, never the save name [inferred from the manifest keying, §9; checked by the repro's save-as-free
  reload only].
- **Manifest row**: a re-clouded lot is a row of the born set with flag `CL_PAGED` (16 since §40; was 8) and its generation as a 6th column
  (old 5-column rows read generation 0). The save writes the lot as it is in memory (empty, or ponds / placeholders = foreign);
  the row names its page. Reload: `ClReloadTakes` as for born rows; a changed world file refills born rows only (`ClPlanFlags`):
  a paged row's source is always its page file. **Built** (selftest `--clouded`).
- **Prune**: `ClPrunePages` after each manifest write deletes a page that no kept manifest (newest 5, plus every manifest with a page since §40 R5c) and no live row names; an
  unreadable manifest keeps every page. **Built**.
- **Save while a page-out is in flight**: refused (the script save cycle is open, Atlas `AtlasSaveBlock`); the page-out takes one
  frame and runs only from the harness op or a trigger, never during a save (`wm+0x45`).
- Nothing goes in the `.sims3`. A save loaded without the mod keeps the lot as saved (empty shell): the trade Rodney accepted for
  born lots (§19.4) now covers player changes too. **Decision for Rodney (D3)**: acceptable for re-clouded lots?

### 36.4 Never re-cloud (`CloudedCore.RecloudDecide`, built)

World lot; unknown active household (unknown scope = household); active lot; household home and property; houseboat; a Sim on the
lot; near a household Sim (250 m rectangle distance) or the selected Sim; a Sim, role, situation or service refers to the lot
(NPC homes included); an object in use; an interaction targets the lot or its objects; a route ends on or crosses it. Any unknown
fact refuses. Pins, residential, venue type and future world do not matter (the page is current state, not the world file).
Per object (P1 `ObjectsRefusal`): no script proxy, a Sim, in use, held by a Sim, in a Sim's inventory, current lot elsewhere,
parent chain too long, unknown class scope. These are the never-list, not stopgaps: each names a Sim-side holder that stays live.

### 36.5 Triggers

1. RC1: harness op `CloudedBornCheck("recloud:<lot id>")` and `("recloud-in:<lot id>")` (switch `cloudedrecloud`, tuning
   `kCloudedRecloud`, default off).
2. Later, default off: memory pressure (`[MemDiag]` budget), distance from every household Sim > 3 x FarM.

### 36.6 RC1 status

Built (this branch): never-re-cloud rule + selftests and one mutation per rule (each FAILs `cloudedcensus`); native page rows,
page-name parse, page-keep and plan rules, `ClPrunePages`, selftest `--clouded` and mutations. Counter slots reserved:
ts3fixes 2006-2011 (re-clouds, page-ins ok, page-ins differ, refused, page files written, page files read); ledger §666.

NOT built (handoff `docs/handoff/recloud-rc1b-1204.md`): the move of P1 `OutBegin` / `OutWrite` / page-file `In` into
`clouded.cpp`, and of `Seed` / `PageMarshaler` / page set / `Detach` / `Reattach` / `Drop` / `Verify` into ts3fixes; the harness
ops; build registration; repro `recloud-sv` and queue `recloud-rc1-1204.json`. Reason: ~1,000 lines of port that has never passed
an out / drop / in / equal round trip in game (Atlas P1 rerun1-1204: 169 vs 167, inventory paged inline, fix not rerun), larger
than this agent's context budget; a queue pinned to a build that does not exist cannot dry-run.

### 36.7 Design questions for Rodney

- **D1 (tokens across a reload)**: answered in §36.9 (ids survive for objects in memory at save; Sims key on `SimDescriptionId`). Original question: `PageMarshaler` tokens name outside objects by id. A page written before a save and read after
  the reload needs the same ids. EA keeps object ids across a save [inferred, docs/51 §666]; the repro's save/reload step is the
  proof. If ids change, the page needs the save's id map (a second sidecar).
- **D2 (two open holders)**: static `ReactionBroadcasterParams` and the script message scope are not handled by P1. Options:
  (a) tokenise both in `Seed` (preferred: no refusal), (b) refuse lots holding a broadcaster with static params (a stopgap, not
  allowed). RC1b does (a) or stops.
- **D3**: a save loaded without the mod loses re-clouded lots' content (player changes), not only world-file content.

### 36.8 RC1b managed half (2026-12-05, static + offline selftest; NOT RUN)

Branch `feature/recloud-1204`. Atlas P1 page-out script half (Atlas origin/main b7cbf13 `PagedLots.cs` + `PageSetCore.cs` with
the option-B inventory fix 4a42969) moved into ts3fixes: `mods/ts3fixes/src/CloudedRecloud.cs` (game side) and
`RecloudCore.cs` (pure). Switch `cloudedrecloud`, tuning `kCloudedRecloud` (default off). Atlas later calls this copy.

- **Out** (`CloudedBornCheck("recloud[:<hex id>]")`): live facts -> `CloudedCore.RecloudDecide` (household, selected Sim,
  unknown scope refuse; `SelectedNear`, `ObjectsInUse`, `OpenInteractions`, `PendingRoutes` filled here, the household reference
  walk folds into `SimRefers`), per-object refusals as P1 `ObjectsRefusal`, page set, `OutBegin` -> `RcSeed` on
  `ScriptCore.LoadSaveManager.mObjectGroupWriter.mVisited` -> `OutWrite(count, census, same)`; a managed exception in Seed ends
  the cycle through `OutAbort` (native contract, lot untouched). Then detach kept objects and `Destroy` the vector; any outside
  or kept object destroyed, or objects left, sets the sticky damaged flag. Log `recloud out lot=<id> objects=<n> census=0x.. same=0|1 kept=..`.
- **In**: the born page-in (`CbPageIn`: must-load, `recloud-in`, the save); the fill never takes a re-clouded lot. After script
  init `RcFinish` reattaches kept objects and compares the native-vector `id:class` census with the census at re-cloud:
  `recloud in lot=<id> census=equal|differs ...`; `unresolved=` / `Dangling=` appear only when non-zero.
- **D1** (tokens): one function (`RcTokenFor` / `RecloudCore.TokenKind`): Sims by `SimDescriptionId` (docs/51 I-666-4),
  descriptions by `SimDescriptionId`, households by `HouseholdId`, lots by `LotId`, other objects by `ObjectGuid`.
- **D2**: static `ReactionBroadcasterParams` are tokens at any depth that matters: a static field of type RBP (as P1) and, new,
  an RBP held in an instance field of a static object (`WashingMachineTuning.kRudeAwakeningParameters`,
  `IncenseHolderTuning.kBroadcasterParams`, `MinorPetTerrarium.Tuning.kMournReactionBroadcasterParams`,
  `FireworksBase.Tuning.kWatchFireworksBroadcasterParams`, `BuffBaseTan.Tuning.kTanReactionBroadcasterParams`: the five
  instance RBP fields in the script DLLs [verified, script read]) as token kind 8 (type, static field, instance field).
  `ReactionBroadcaster.BroadcasterParams` is a persisted public field [verified], so without the token the page held a copy.
  Script message scope: it is a native page-in step; `AddLotObjectsToScene 0xAC1130`, which the born page-in calls, opens it
  itself (docs/50 [verified]); the outer scope of `Lot_LoadObjectLayer` and `0xB22B00` belong to native. No managed handler for
  message ids `0x4C55E8C` / `0x4C55EFA` exists in the decompiled ScriptCore / SimIFace / gameplay DLLs (searched hex and decimal).
- **D3** (save): `DisposeSaveHook.SaveHook` (installed always by `Apply`, not under its switch) calls `RecloudSavePageIn` before
  `SaveOrig`: each re-clouded lot whose row is a page (`PagedState & 8`) pages in synchronously (yields for script init when the
  save runs in a task), reattach + census check, `recloud save page-in lot=<id> objects=<n> ms=<t>`. Unchanged =
  `RecloudCore.Unchanged`: census at re-cloud equals the census recorded when the lot's born check passed this session, and no
  kept object (a kept item would be saved beside a world-file copy of its container); unchanged lots pass `same=1` and stay clouded.
- **169 vs 167**: `RecloudCore.Token` makes every non-vector kind a token (kept inventory never inline) and the census reads the
  native lot vector only (`RcCensus`), so kept inventory objects are outside both the page and the count; selftest
  `tools/selftest/recloud` (49 checks, 10 mutations each FAIL, one is the pre-option-B Seed).
- Counters 5230-5235 (re-clouds, page-ins ok, page-ins differ, refused, page files written, page rows paged in): the
  registry tool's 2006-2011 are `ageupswap` / `outfitwaitpoll` slots in code, so a free block under `kCounterSlots` 5320
  (outside Dalexlol's far block) was reserved by hand in `registry-reservations.json` + docs/registry.md; the 2006-2011 rows are released.
- Repro `recloud-sv`, queue `tools/harness/queues/recloud-rc1-1204.json` (correctness; build pins are placeholders).

### 36.9 RC1b native half, D1 answer, builds (2026-12-05, static + selftest; NOT RUN)

- **Native** (`clouded.cpp`, moved from Atlas `pagedlots.cpp` `OutBegin` / `OutWrite`): internal calls on `Ts3Fixes.CloudedNative`
  `OutBegin(lo, hi)` (0; -1 switch off or a page-out open, -2 no world or a save running, -3 no lot, -4 no object layer,
  -5 no objects, -6 no guid / folder, -7 page-in in flight, already clouded or set full, -8 no free generation, -9 package,
  -10..-13 script context, -99 fault), `OutWrite(count, census, same)` (0; -1 nothing open, -20 cycle did not end, -21 package
  incomplete or set full, -22 rename, -23 header, -25 lot left the world, -99), `OutAbort`, `LotObject`, `Imposter`,
  `PagedState` (flags: 8 paged, 16 same). Page `page.<id>.<gen>.pkg` + 64-byte `.hdr` (CRC-32, length) in `ClDir()`;
  `ClPageInImpl` takes the page for a `CL_PAGED` row (header check instead of the world-file size/time). A `CL_SAME` row is
  written as a plain 5-column born row (`same` is ignored when the set has no `.world` source). Save backstop: a paged row still
  clouded at save keeps its page and logs `clouded: save kept paged lot=..`. Addresses re-read with capstone on Steam 1.67:
  writer `0x7D3EC0` / `0x7D3F70` / `0x7D4420`, table save `0x7D6710`, set mode `0x936DB0`, script save begin `0x94ED90` and
  end `0x94F3D0` (vtable +0x1C, `ret 4`, new: used by `OutAbort`), lot save `0xC6F520`, package `0x4A8F70` (docs/68 row).
  Selftest `--clouded`: page name round trip, next generation, `CL_SAME` rows as born rows, header CRC; 5 mutations FAIL.
- **D1 (object ids across save/reload)** [verified, static]: EA's lot load (`0xC70320` -> `ObjectService_CreateFromStream
  0x939B60`, call `0xC71067`) reserves each saved object's own id (`0x9399F0`); no old-to-new map. Ids survive only for objects
  in memory at the save; a script create after load draws a random id (`0x939680`), so a Sim instantiated after load gets a new
  `ObjectId` [inferred, I-666-4]. EA links objects inside a save by `PersistWriter` table index, never by id. Tokens therefore
  key Sims and descriptions on `SimDescriptionId`, households on `HouseholdId`, lots on `LotId` and only plain objects on
  `ObjectGuid` (docs/51 I-666-1 now verified for the load path). With D3 a page is read after a reload only in the backstop case.
- **169 vs 167 (Atlas P1 rerun1-1204)**: cause [verified in atlas.log, mechanism inferred, Atlas `docs/handoff/p1-inventory-page-set-1204.md`]:
  inventory contents are not in the lot vector, so the page writer wrote each content object inline as a script record with no
  native object; after page-in EA's inventory fix-up dropped those unbound copies into the world on the lot (`ComputerLaptop`,
  `UberBoxPedestal`: 167 -> 169 during init). Fixed in the moved code: kept inventory / slotted children are tokens (stay live,
  reattached), the census counts the native vector only.
- **Counters** 5230-5235 (§36.8). **Builds**: `native.recloud-rc1-1204`, `ts3fixes.recloud-rc1-1204` (kCloudedBorn,
  kCloudedVacant, kCloudedRecloud True) in builds.json. **Queue** `recloud-rc1-1204` (repro `recloud-sv`): correctness, dry-run
  clean, NOT armed.
- **Risks**: "unchanged" = the `id:class` census equals the born-check census: a move-only NPC change on a re-clouded lot counts
  as unchanged and is refilled from the world file at reload. The save page-in waits for script init inside the save hook;
  untested when the save runs outside a task. Every outside object is a token (shortcut: fine for RC1, revisit if pages grow).

### 36.10 RC1c: "unchanged" made exact, every re-clouded lot is a page row (2026-12-05, static + selftest; NOT RUN)

Gap (RC1b, §36.9 risks): `RecloudCore.Unchanged` called a re-clouded lot unchanged when its `id:class` census equalled the
census of its born check. A lot where an NPC only moved, turned, dirtied, broke or burnt an object, or changed an inventory or
a script field, kept the same census, was written as a born row (`CL_SAME`) and refilled from the world file at the reload:
the change was lost. That breaks "fast paths exact, no gaps".

**Rule chosen: every re-clouded lot is changed** (a `CL_PAGED` page row; D3 pages it in before EA writes the save).
- An exact "page == world file" compare is not possible at a sane cost [inferred from §36.1 / §36.9]: the page is EA's
  per-lot *save* writer (`+0x28`) output and carries live sim state (object ages, timers, script fields, token ids), the world
  file holds the authored layer read through `+0x24`; byte equality would never hold even for an untouched lot, and a canonical
  hash would have to walk every persisted field of every object (re-implementing EA's serializer). Lots that age or tick
  (plants, timers) would almost never compare equal anyway, so the census shortcut saved little.
- Born lots (never paged in) keep the born rule (manifest row, world file): untouched by this change.
- Code: `RecloudCore.Unchanged` returns false (arguments kept, the `same=` log field stays and always reads 0); native
  `ClOutWriteImpl` never honours `same=1` (logs `recloud same ignored`), so an older managed build cannot make a born row
  either. `CL_SAME` plumbing stays unused (shortcut comment in `clouded.cpp`).
- **Save cost**: one born-style page-in per re-clouded lot still out at the save, synchronous in the save hook. Logged per lot
  as `recloud save page-in lot=.. objects=N ms=T`. Expected ~85-120 ms per lot (the born per-lot cost, §1 [verified as a
  division of measured totals]) plus script init; measured by the queue below. A lot that is already paged in costs nothing.
- **Pose check** (new, game side): `RcPose` = sorted `class@x,y,z/fx,fz` lines (`RecloudCore.PoseLine`, cm / hundredths,
  invariant) of the native lot vector. Taken at re-cloud and compared at page-in (`recloud in ... pose=equal|differs`, a
  difference counts as in-differ), taken at the save and compared after the reload (`recloud: status ... pose equal N differs M`,
  appended at the end of the status line).
- Harness op `recloud-move`: moves (`PlaceAtGoodLocation` 1.5 m off) and turns one free object (no parent, not in use, not a
  Sim) on an unchanged born lot that `RecloudDecide` and the per-object refusals accept (household, selected-Sim and unknown
  scope refused there); the moved lot is picked first by `recloud` with no id.
- Selftest `tools/selftest/recloud` (53 checks): moved-object fixture (census equal, pose differs -> changed), state fixture
  (rotation, census equal -> changed), pose format; mutations 10 of 10 FAIL, incl. "RC1b census rule restored" and "pose ignores
  position".
- Builds `native.recloud-rc1c-1204`, `ts3fixes.recloud-rc1c-1204` (kCloudedBorn, kCloudedVacant, kCloudedRecloud True); repro
  `recloud-sv-move` (new id, so the armed `recloud-rc1-1204` / `recloud-sv` stay as pinned); queue `recloud-rc1c-1204.json`
  (correctness), NOT armed.
- Not covered by the pose check: dirt, breakage, fire damage, inventory and script-field state. They are exact by the rule (the
  page / the save carries them), but only class, count, position and orientation are compared in game.

## 24. recloud-rc1c FAIL: the §22 stuck lot, rc1d = rc1c + p2o (2026-12-05, triage)

recloud-rc1c-1204 FAIL (29.5 min): the born fill never finished (`status left 2 ... failed 1`, then `left` stuck at 1 for 1200 s), so
no `recloud out/in` line ran [verified, log]. `ts3native.log`: `foreign lot=0x0908001D21C2C960 objects=3 classes WeatherStone,LotPond`,
then `pagein ... why=fill rc=-7`: the §22 stuck lot (EA's own stone, an engine object scripts cannot see); recloud-1204 was branched
before clouded-p2o. Fix = merge `bugfix/clouded-born-mark-1204` (185b516f6, 6793f9e75); the re-cloud section moved from §36 to §36.
Builds `native.recloud-rc1d-1204` (native source unchanged by the merge), `ts3fixes.recloud-rc1d-1204` (`--on kCloudedBorn,kCloudedVacant,
kCloudedRecloud`, tuning equal to rc1c); queue `recloud-rc1d-1204.json`, dry-run clean, NOT RUN, not armed.

## 25. recloud-rc1d FAIL: the harness pick stalled the sim thread, rc1e (2026-12-05, triage)

recloud-rc1d-1204 FAIL (9.4 min): born fill reached `left 0`, `recloud-move` moved `SoilAutoPlantLime` on lot `0x0908001F397A8970`,
then `CloudedBornCheck("recloud")` got `no reply to 'reflect_call'` (the harness agent timeout is 8 s). No crash report, no hang
capture, no ScriptError from our code (the two NRaas ErrorTrap files are correction logs only) [verified, logs]. The game was alive:
Apex logged render-thread lines until 02:18:49 and the probe detached cleanly [verified]. `ts3native.log` has no line after the move,
so the stall came before the first native page-out call or any `recloud refused` / `out` line [verified]. The memory sampler shows
the managed heap's free space falling 155 -> 5.9 MB in the 10 s after the call [verified, memory.csv]: heavy managed allocation.

Cause [inferred, strong]: `RcPick` (the op without a lot id) ran `RcFacts` for every non-world lot before ranking. `RcFacts` builds
the Sim refs, script refs, a household reflection walk (up to 60000 nodes) and the route walks; all are lot-independent. `recloud-move`
(stops at its first accepted lot) alone took ~3 s, so ~60 lots run far past 8 s on the sim thread. Not lot specific: the plant /
LotPond / WeatherStone lot never reached the page-out.

Fix (rc1e, commit 612cb4cf0): `RcPick` ranks every lot by its census (native, cheap), checks them in `RecloudCore.PickOrder` (rank,
then world order) and stops at the first accept, the same lot as before; the lot-independent walks are computed once per harness op
(`RcWalk`, set in `RcHarness`, null outside it) and shared by the pick and `RcOut`. Detector: `recloud pick lot= lots= checked= ms=`.
Selftest recloud 55 checks, mutation 11 (pick order ignores ranks) caught. Builds: native unchanged (`native.recloud-rc1d-1204`),
`ts3fixes.recloud-rc1e-1204` (`--on kCloudedBorn,kCloudedVacant,kCloudedRecloud`, read back true); queue `recloud-rc1e-1204.json`,
dry-run clean, NOT RUN, not armed. Open: the single facts walk in `RcOut` still blocks the sim thread ~1-3 s per re-cloud; a
production trigger (not the harness) needs it cheaper or sliced.

## 39. recloud-rc1e FAIL: the harness move found no lot free at that moment, rc1f (2026-12-05, triage)

recloud-rc1e-1204 FAIL (9.1 min): `recloud-move` answered `recloud: move none placed (born baselines 6)`; in rc1d the same step
moved `SoilAutoPlantLime` on `0x0908001F397A8970` [verified, logs]. Not a race with the fill: `born baselines 6` means all six born
checks had passed and recorded their baseline (`RcBornPassed`) before the move, and `CloudedBornLeft` read 0 at 18:50:55, one second
before it [verified, log]. Not the rc1e pick change: `RcMove` does not use `RcPick` / `PickOrder`, and the shared `RcWalk` holds only
the lot-independent walks of one call, the same values the per-lot walks gave in rc1d [verified, source 612cb4cf0].

Cause [inferred, not provable from rc1e's logs]: `RcMove` skipped every born lot silently. It needs, at the one moment of the call, the
census equal to the baseline and `RecloudDecide` plus the object refusals to accept; several of those are live and short-lived (a Sim
routing near the lot, an object in use, the household or selected Sim near). The game ran at normal speed for the fill, so one call
can find all six refused; rc1d's call found one free. A hollow repro: the move under test never happened.

Fix (rc1f, harness + a detector; fix behaviour unchanged): the `none placed` answer and a log line now name each born lot's skip
reason (`skips <lot> census differs | <RecloudDecide reason> | object ...: in use | no free object placed (tried N)`); the repro
step polls the op (`until` with the new `matches` condition, a regex on the answer, every 10 s, maxS 300, hollow text names the
skips) until it places one object; a refused call changes nothing. `matches` is shared by repro.ts and repro-loop.ts (`condMet`),
linted like `mustMatch` with `regexCases` (real rc1d / rc1e lines); repro-loop self-check covers it, mutation (`&&` to `||`) caught.
Build `ts3fixes.recloud-rc1f-1204` (`--on kCloudedBorn,kCloudedVacant,kCloudedRecloud`), native unchanged (`native.recloud-rc1d-1204`);
queue `recloud-rc1f-1204.json`, NOT RUN, not armed. Open: step 12 (`recloud`, no id) can still find the moved lot refused for a moment
and page out another lot; the reasons in the log will show it.

## 29. recloud-rc1f FAIL: the pick's census walked the world per object, rc1g (2026-12-05, triage)

recloud-rc1f-1204 FAIL (9.2 min): the move worked (`recloud: move lot=0x0908001F397A8970 class SoilAutoPlantLime ... turned`, 1 s),
then `CloudedBornCheck("recloud")` got `ERROR no reply to 'reflect_call'` (8 s) [verified, job log]. `ts3native.log` has no line
after the move: not even `recloud pick ... ms=`, which `RcPick` writes before `RcOut` starts, so the stall was inside `RcPick`
[verified, log + source]. No hang capture; the two ErrorTrap files are NRaas correction logs. The managed heap stayed flat during
the stall (memory.csv `gcFreeMB` 161.9 -> 159.1 at 03:51:39, inside the call) [verified]: not the heavy-allocation picture of rc1d.

Cause [inferred, strong; timing not measured]: `RcPick` (rc1e) ranked every lot of the world by its census first. `RcCensus` asks
native `LotCount` once and `LotObject` per index; every `LotObject` ran `ClFindLot`, which walks every lot node of the world tree with
a `VirtualQuery` (`Readable`) per node. So the pick cost (objects on all lots) x (a full world walk), thousands of world walks on
Sunset Valley, on the sim thread. `recloud-move` was fast because it censuses only the six born lots. The same cost sits in every
census and pose read (page-in checks, the save page-in), smaller there. The reflection walks of §25 are not ruled out as a second
cost, so they were made cheaper too.

Fix (rc1g, commit bb6d42423):
- native `clouded.cpp`: `LotCount` finds the lot afresh and arms a one-entry memo; `LotObject` reuses it for the same id while the
  node still reads as that lot (vtable, id). The managed census asks both in one sim-thread call with no yield between. Every other
  `ClFindLot` caller still walks (the OutWrite "lot left the tree" check stays exact). Memo cleared on quit.
- `RcPick`: only lots with a born baseline are censused for the rank; the others are censused when their turn to be checked comes
  (rank order, first accept, as rc1e).
- reflection walks (`RcReach`, `RcDangling`): `RecloudCore.Fields` caches the walkable fields per type; ref-free structs and
  ref-free struct arrays are skipped (no children, the lots found stay the same); `Children` gets the node budget left and answers
  incomplete when a node has more children than that (the same refusal as the cap: `SimRefers` / `PendingRoutes` unknown); the walk
  stops once walked + queued nodes pass the cap (every queued node would be counted: same answer, sooner).
- harness op begin + poll: `recloud[:id]` only queues (`recloud: begun recloud`), `CbStep` runs it on the next unpaused frame of
  the clouded task (one call, so every fact is read at one moment, and no sim-state work while paused), `recloud-poll` answers
  `recloud: running ...` and then the result. Before each stage a `recloud stage=<name> ms=` line goes to `ts3native.log`
  (pick-rank, pick-check, census, facts, refs, walk-route, walk-house, pageset, begin, seed, write, detach, destroy, done): a stall
  names its stage. Repros `recloud-sv` / `recloud-sv-move`: each `recloud` step is begin + `until` poll (every 2 s, maxS 90).
- Not sliced over ticks: the decision needs every fact at one moment (exactness); slicing would need a re-check of every walked fact
  at the end. Expected cost per re-cloud [inferred]: tens to a few hundred ms (one world walk per lot checked plus one VirtualQuery per
  object; the walks with cached fields). The rc1g `stage=` lines measure it; if a stage still costs seconds, that stage is next.

Selftest recloud 63 checks (walk steps, a 60000-node walk 8 ms on host .NET), mutations 15 of 15 caught (4 new: struct arrays boxed,
array budget ignored, no field cache, ref-free struct fields kept). Native selftest `clouded: PASS` (the memo has no offline test:
it needs the game's lot tree). Builds `native.recloud-rc1g-1204` (asi 3b48c819a3d9, version 0.36.311-m1203m) and
`ts3fixes.recloud-rc1g-1204` (`--on kCloudedBorn,kCloudedVacant,kCloudedRecloud`, read back true); queue `recloud-rc1g-1204.json`
(logRequire `recloud stage=done` x2), dry-run clean, NOT RUN, not armed.

## 32. recloud-rc1g FAIL: no clouded task after the world reload, rc1h (2026-12-05, triage)

recloud-rc1g-1204 FAIL (9.5 min): the move step worked (`recloud: move lot=0x0908001F397A8970 ... turned`), then
`CloudedBornCheck("recloud")` answered `recloud: REFUSED clouded task not running` (job log 21:06:25) [verified]. The log has two
`cloudedborn: world SunsetValley` lines (born lots 0, then 6): the job loads a world twice [verified].

Cause [inferred from source; no log line proves the task state]: `CbWorldLoaded` started the task only when `sCbRunning` was false.
At the second load the first task was still winding down (it sees the epoch change on its next frame and only then cleared
`sCbRunning`), so the new world got no task; the old one then ended. Nothing ran the queued re-cloud, and the begin op refused. Not
a "task exits at left 0" case: the loop runs until the epoch changes or the world shuts down.

Fix (rc1h, commit e44774c08): one task per world epoch (`sCbTaskEp`, `RecloudCore.TaskNeeded`); a stale task's exit no longer
clears the new one's flag; the begin op calls `CbEnsureTask()`, so a task that ended is restarted when an op is queued (refuses only
when the native is not live). The task still ends with its world; no idle exit (the loop is a cheap `Sleep(0)`, and must-loads and
checks need it). Pause/CAS gating unchanged (`RcStep` waits while paused). Selftest recloud 67 checks, mutation 16 of 16 caught (new:
a new epoch gets no task). Native unchanged (`native.recloud-rc1g-1204`); `ts3fixes.recloud-rc1h-1204` (`--on
kCloudedBorn,kCloudedVacant,kCloudedRecloud`, read back true); queue `recloud-rc1h-1204.json`, dry-run clean, NOT RUN, not armed.

## 40. Re-cloud gap table: R2-R5 fixed, static gap pass (2026-12-05, static + selftest, rc1i built, NOT RUN)

Branch `feature/recloud-1204` after merging `gaps/clouded-1205` (re-cloud §23 and §26 clashed with clouded's §23 Bridgeport and
§26 per-lot tables: renumbered §36 and §39, every reference moved; old §21.x code comments now say §36.x). Row flag clash:
clouded's `CL_WBDATA` took 8, so `CL_PAGED` is now 16 and `CL_SAME` 32 (`RecloudCore.kClPaged` 16); rc1-rc1h manifests
(test-only) with flag 8 would read as world-builder rows. Gap source: gap audit C (branch `gaps/c-audit-1205`, its §38 R1-R6).

| # | Item | Status | Evidence | Fix | Runtime line |
|---|---|---|---|---|---|
| R1 | Re-cloud end to end never ran | needs runtime | rc1c-rc1h each failed before the first full out/in | - | `recloud-rc1i-1204` |
| R2 | Reflection scan over all gameplay types per page-out | **fixed** | `RcBuildStatics` ran `GetTypes`/`GetFields` on every re-cloud | `RecloudCore.FieldScan`: field list once per assembly set, values read at every re-cloud (lazy tunings stay exact); test + mutation 19 + wiring check | `recloud stage=seed` minus `stage=pageset` ms |
| R3 | Two clouded tasks for one world epoch | **fixed** | `CbTask` read `sCbEpoch` at its first frame: a task queued before two reloads served the new epoch beside that epoch's own task | epoch passed to the `CbTask` constructor, `RecloudCore.TaskRuns(created, now, shutdown)`; test + mutation 17 + wiring | - |
| R4 | NPC home with no resident instantiated re-clouds | **fixed** | `RecloudDecide` had no `Occupied` fact; residents not in the world never set `SimRefers` | `kOccupied` (`lot.Household != null`) in both `RecloudDecide` arrays, after houseboat; NPC homes never re-cloud until far-Sim; census test loops it at yes/unknown/odd, mutation FAILs | - |
| R5a | Re-cloud during the pre-save page-in (empty-shell save) | **fixed** | [verified, decompiled `OptionsModel.SaveGame`] `mSaveInProgress` is set inside `SaveGame`, after our `DisposeSaveHook` pre-step; the page-in yields (`Simulator.Sleep(0)`), so the clouded task could run a queued `RcOut` | `sRcSaving` set around the page-in walk; `RcStep` waits (`RecloudCore.StepRuns(job, paused, saving)`), the job stays queued; test + mutation 18 + 2 wiring checks | `recloud save page-in lot=` before `born manifest-written` |
| R5b | A check finishing in the yield breaks the save walk | **fixed** | `sRcLots[id]` threw for a lot paged in meanwhile; the hook's catch skipped every later lot | `TryGetValue` + skip line, per-lot try/catch, `sCbChecks.Remove(k)` decides who finishes the check (no double `CbFinish`); wiring check | `recloud save skip lot=` (allowed), `recloud save page-in ... threw` (must not print) |
| R5c | Page files pruned while an older save needs them | **fixed** | `ClPrune` kept the newest 5 manifests whatever they named; `ClPrunePages` then deleted their pages (EA's `.backup` or a copied save loads with the older manifest) | `ClPruneVictim`: a manifest with a `CL_PAGED` row (or unreadable) is never pruned; beyond the newest 5 only page-free ones go; `ClPrunePages` rows grow (no 5-manifest cap); native selftest + manual mutation (FAILs at the first assert). shortcut: paged manifests accumulate per game | `clouded: recloud page pruned` names no page a kept manifest lists |
| H1 | Holder: lot objects, ponds, placeholders, inventories, slotted, statics, broadcaster params (§36.2) | verified by code + selftest | §36.8-§36.10: page set, `Seed` tokens (D1 ids, D2 static params tokenised), detach/reattach | none | rc1i `recloud: in ... equal` |
| H2 | Holder: script message scope | verified | §36.8: opened by `AddLotObjectsToScene` in the born page-in path | none | - |
| H3 | Holder: Sims, roles, situations, services | verified + R4 | `RecloudDecide` never list plus `Occupied` | R4 | - |
| H4 | Holder: imposter byte `lot+0xBA` | verified | `Imposter(lo, hi, 0)` before `OutBegin`, saved around every save | none | - |
| S1 | Save/reload: unchanged lot saved as a born row | verified by selftest | `ClSaveRow` (CL_SAME), `RecloudCore.SavePageIn` | none | rc1i reload `recloud reload ... equal` |
| S2 | Save loaded without the mod | decision D3 (open for Rodney) | the `.sims3` holds the lot as saved; R5a makes that the paged-in content for every changed lot | none | - |
| P1 | Pause/CAS/build/menus gating | verified | `RcStep` returns while paused; `RcOut` refuses outside live mode and during a save | R5a adds the save page-in | `recloud-poll` answers `(waits: paused)` |
| C1 | Cost: facts walk per re-cloud (~1-3 s, §25/§29) | inferred, needs runtime | one `RcWalk` per op; pick checks lots in rank order | none here | `recloud stage=` lines (already in the queue's log) |
| L1 | Page file lifecycle: write, keep, prune, read | verified by selftest | generations immutable, `ClPageKept` + R5c | R5c | as R5c |

Diagnostics added: one line each, `recloud save skip lot=` and `recloud save page-in lot=... threw` (both in the save walk).
Nothing else needs a new run line: every remaining runtime item already has a stage or result line in `recloud-rc1i-1204`.

### 42.3 D10: re-cloud of NPC homes through the shared de-sim stub (2026-12-05, static, built, not run; merges under §42 of the gap F branch)

Branch `gaps/f2-recloud-desim-1205` (off `feature/recloud-1204`). Design and gap table of the stub: docs/370 §42 on `gaps/f-desim-stub-1205`
(module `UnloadDesim.cs` / `UnloadDesimCore.cs`, switch `kCloudedDesimStub` / `unloaddesim`, default off; copied here unchanged). R4 (§40, NPC homes never
re-cloud) is replaced while the switch is on: `RcFacts` sets `DesimClear` only when the household reference walk is complete and
does not reach the lot; `RecloudDecide` then skips the four NPC-home rules (occupied, Sim on, Sim refers, residential); a non-household
Sim that is on the lot, lives there or has a queued target on it no longer counts as an open interaction (exit slot / posture container still
refuse); `RecloudOut` calls `ClearArea(lot, "recloud", false)` (household, selected, unknown-scope and odd Sims refuse) and holds the page-out
(`desim in flight`) until every touched Sim is destroyed or off the lot. Switch off: R4 unchanged (selftest D10 cases + mutation in
`tools/selftest/cloudedcensus`). Harness op `recloud-npc` (a loaded NPC home, one with a Sim on it first; retries the in-flight refusal
up to 60 s). Build `ts3fixes.recloud-rc1j-1204` (`--on kCloudedBorn,kCloudedVacant,kCloudedRecloud,kCloudedDesimStub`), queue
`recloud-rc1j-1204` (rc1i + read-back, `household-touched` forbidden, soft steps `recloud-npc`, `desimstate`, `desimhome`). NOT ARMED.
[inferred, docs/51 on the gap F branch] a non-household Sim routing near the lot to a terrain point still refuses (`PendingRoutes`, transient).

## 43. First page-in at Play refused rc=-7 on every vacant lot; a lag now settles uncounted (2026-12-05, static, built, NOT RUN)

Logs: `recloud-rc1i-1204-...-sv-recloud-rc1i-2330-ts3native.log` (re-cloud line) and `clouded-p2-rerun19-1205-...-sv-clouded-p2-2113`
(born line): game 2, all 14 vacant residential born lots `why=play flow rc=-7` on the first try, each paged in exact on the backoff
retry 5 s later (`failed 14 forced 14`; `forced` counts Play Flow loads, not retries). The same 14 lots passed first try in
`clouded-all-gapbc-1205` SV, `clouded-p2-rerun6` and `-rerun16`: a race, on both lines, not a re-cloud regression.

1. **17 marked lots (rc1g: 6) is expected** [verified, log]. rc1g predates the `gaps/clouded-1205` merge (mark: `a Sim is on the
   lot 37, pinned object 37`); rc1i and the born line's gapbc SV both mark 17 (`vacant-later True`, 14 vacant residential + 3
   community/park). Nothing wrong with the mark.
2. **What was on the lots** [verified, log arithmetic]: native `foreign-objects objects=N` = the lot's `arch` count (Stairs, Pool)
   + 2 (+3 on two lots), identical in rc1i and rerun19: EA's `EnsureLotObjects` placeholders (§13.2) beside the architecture
   objects (§31). No `kept ... hidden=` line on the retry, so script and native agreed 5 s later: nothing foreign stayed.
3. **Why the first try refused** [inferred, two known lags]: `CbClearEnsure` returns -7 when (a) the first try sees a different
   count than the native list (`KeepBeside` exact; §17/§22: script init pending, `rerun9 game 2`), or (b) the destroyed
   placeholders are still on the native list (§30: a destroy leaves the lot list passes later). Either way the old code counted a
   failure and backed off 5 s. Which of the two fired is not in the log (counter 1961 is not reported); the new `settled` line names it.
4. **Fix (`ts3fixes.recloud-rc1k-1204`; managed only, native unchanged)**: `CbClearEnsure(id, out lag)` reports `view` (a) or
   `destroy` (b); `CbPageIn` then retries on the next frame without a failure, backoff or `pagein ... rc=` line
   (`CloudedCore.SettleWait`, cap `kSettleMaxTries` 60 tries), and logs `cloudedborn: settled lot=.. tries=N lag=view|destroy`
   when the lot comes in. A real refusal (object in use, household, a retry that still sees a foreign object) and the cap fall
   to the old counted path: the backoff retry stays the ceiling and now logs `cloudedborn: pagein-forced-retry lot=.. failed=N`.
   Household lots are never born and `CbClearEnsure` still refuses them first (unchanged). Stone lots with native-only objects
   (§22, §33) wait the 60 uncounted tries, then take the counted retry as before.
5. **Tests**: cloudedcensus +7 `SettleWait` / `LagName` cases, a source check (the settle sits before the counted failure, both
   lag sites wired, the forced-retry line exists) and a mutation (no cap) that FAILs. Queue `recloud-rc1k-1204` = rc1j repinned to
   rc1k plus a gate: `why=play flow rc=-` and `pagein-forced-retry .* why=play flow` must not appear. The fix is its own commit
   for a cherry-pick into `gaps/e-classifier-1205` (born line has the same race, rerun19). NOT RUN.

## 59. recloud-rc1k FAIL: re-cloud page-in brings plants back with `PlantDef` null; EA deletes them at the reload (2026-12-05, triage, built, NOT RUN)

Job `sv-recloud-rc1k` (queue `recloud-rc1k-1204`, Sunset Valley, lot `0x0908001F397A8970` "Sunnyside Strand", 22 objects:
4 decor plants, 4 `SoilAutoPlant`, 3 `PlantLargeTree`, 1 `HarvestPlantFrostable`, ingredients, 6 spawned plants/produce).
- First page-in after the moved-object re-cloud: `census=equal objects=22/22 ... pose=differs` (in-differ 1). Same second,
  NRaas ScriptErrors: `NullReferenceException` in `Plant.StartVFX` from `Plant.OnStartup` (`HarvestPlant.OnStartup`,
  `GameObject.Init`, `ScriptProxy.PostLoad`) for "Big Ol' Tree" and "Ground Vines" on that lot; again at the save page-in.
- Reload: `recloud reload ... census=differs objects=4/22 ids=changed pose=differs`; the same NREs at PostLoad of the save.
- Cause [verified static, mechanism of the loss inferred]: `StartVFX` only dereferences `PlantDef` (IL `ldfld PlantDef;
  ldfld VFXName` behind `mGrowthState == Harvest`), so the page brought the plants back with `PlantDef == null`.
  `Plant.OnLoad` then calls `GameObject.RegisterForDeletePostWorldLoad(this)` for a null `PlantDef`; the save wrote the nulls
  and the reload deleted every plant (and what hangs off them): 4 of 22 left, the decor plants. The page writes the
  `PlantDefinition.mDictionary` instances as `kTokStaticKey` tokens and all tokens read back (unresolved 0), so why the field
  ends null is still open.
- Change (switch `cloudedrecloud`, game side only): at re-cloud every non-null reference field of each lot-vector object is
  recorded (`id:Type.field`; a `PlantDefinition` keeps its `PlantName`). At page-in every field that came back null is
  listed on the `recloud in` line (`nulled=N repaired=M [Type.field xK, ...]`, counts as in-differ) and a `PlantDefinition`
  field is set back from the plant list by name (EA's own `ImportContent` rule) and taken off EA's post-world-load delete list.
  `pose-was [...] pose-now [...]` (3 lines a side) is added to a pose difference on the in and reload lines, and the reload
  line names the missing classes. Household Sims are never on a re-clouded lot (RecloudDecide refuses), nothing else changes.
- Still unproven: the root of the null (the in line now names every nulled field, collect-all), and which object the first
  in moved (the pose lines name it). Build `ts3fixes.recloud-rc1l-1205`, queue `recloud-rc1k-1204-r1`.
