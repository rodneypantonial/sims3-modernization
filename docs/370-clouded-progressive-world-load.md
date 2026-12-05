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

## 37. Collect-all runs: one clouded run reports every difference (2026-12-05, built, not run)

Rodney's rule: a clouded game run must report **every** difference, not stop at the first. Harness + diag only, no behaviour change.

1. **Soft steps** (`tools/harness/repro.ts`, `repro-loop.ts` `softGate` / `softVerdict`): `"soft": true` on a repro step records a
   failure (step error, `mustMatch`, `until` timeout) as `SOFT FAIL step N <cmd>: ...` and the repro goes on; the run ends
   `FAIL: N soft step failure(s): ...` with every one listed. Crash, hang (stall guard, `watchGame`) and a hard step stay immediate stops;
   a hard stop after soft failures prints them first. `repros.json` `clouded-born-sv/bp/ip`: steps 10 (npcpick), 12 (still empty at the save),
   13 (script spawn), 18 (fill wait), 19 (fill done), 20 (round trip) are soft. repro-loop self-check: gate, verdict, source wiring;
   mutation (`mustMatch` back on a hard `fail()`) FAILs.
2. **Whole diag lines** (`CbDiag` = `DiagPieces` at 470, the a277d5022 split, continuation lines `ts3fixes: + ...`): marked, refused (mark
   refusal reasons + pins), foreign, kept (spawns, hidden, classes), arch, arch-twins (unpaired), pagein, differs, kept-settle,
   roundtrip-diff and the round trip list. `differs` and `roundtrip-diff` add `leveldiff +Class@L1 x2,-Class@L0` (`+` = the lot now holds more
   than the mark, `-` fewer; level = the object's `Level`; the mark's `Lv` list rides next to its class list, cleared at the next mark).
3. **End summary** after the round trip: `clouded summary: world=<w> lots=<listed> equal differs pending kept hidden twins unpaired
   classes=<top diff classes, "+Class@L1 x2,...", at most 12, or none>`. `world=` (one world per run) stands where the brief said `worlds`.
   kept / hidden / twins / unpaired / classes are session totals (reset with the mark).
4. **Offline digest** `node tools/harness/clouded-digest.ts <job log dir> [--prefix <queue>]`: joins the pieces, prints per world every lot
   with a signal (last page-in line not equal, differs, roundtrip-diff, kept, twins, unpaired, foreign), the round trip and summary lines, the
   mark refusal counts, and a class-by-world table. Self-check uses real rerun19 sv and rerun6 ip lines (page-in, kept, round trip,
   arch-twins, a mark-blockers continuation, refusals) plus the new §37 line shapes. Run on rerun6's logs it lists 8 bp / 18 ip lots whose
   check differed at `rc=-21` and the two round-trip lots.
5. **Build** `ts3fixes.clouded-gapb-1205` (commit 120ae0f93, `--on kCloudedBorn,kCloudedVacant`, builds.json read-back true/true,
   sha256 25b7cd7b...); native `clouded-p2h-1205` unchanged. Queue `clouded-all-gapb-1205` (SV + BP + IP in one queue = rerun21 + rerun9
   rules, repinned, plus the summary line required; regexCases for it), dry-run clean, NOT RUN, correctness only (one game per job, ~35 min each).
   Read it with the digest.
6. Not done: the page-in check still runs inside the game's frame loop and its `census=differs` stays a logForbid (the job ends FAIL by design);
   `kept-settle` / `kept` still print classes only for script spawns (hidden native-only objects have no class name; count only).

## 38. Gap audit C: every open or inferred clouded / re-cloud claim (2026-12-05, static, built, not run)

Sources: this doc §22-§35, the re-cloud branch `feature/recloud-1204` §23-§32, docs/51 I-660-*/I-666-*, the code, commit bodies since
12-04. Native Steam 1.67 read with headless Ghidra (REA would not start); managed from the decompiled DLLs (local only). Build
`ts3fixes.clouded-gapc-1205` (commits f4acbe7d9, 0236df616; `--on kCloudedBorn,kCloudedVacant`, builds.json read-back true/true;
native p2h unchanged), NOT RUN. Re-cloud items are on `feature/recloud-1204` and are NOT fixed here (handoff).

| # | Item | Status | Evidence | Fix / commit | Runtime check |
|---|---|---|---|---|---|
| G1 | Dropped Stairs/Pool twin carried world-file state? | **bug, fixed** | EA keys world-builder data by object id (`WorldBuilderData` per-system dictionaries by `ObjectGuid`); `Stairs.LoadWorldBuilderData` reads `mIsHidden` by `ObjectId`, `Pool` is `IHasWorldBuilderData` [verified, decompiled]; the layer copy has the world-file id, the kept copy a new one, so the replay found no data for the kept copy | `CloudedCore.Rekey` + `CbRekeyWbd`: the layer copy's entries move to the kept id before the drop; conflict or unreadable keeps the copy (differs); selftest +6, mutations FAIL (f4acbe7d9) | `arch-twins ... wbd=N` (no `wbdkept=`) |
| G2 | Which copy to keep (I-660-13/14) | **verified** | the modular-stairs pass `0xB22B00` runs inside `Lot_LoadObjectLayer 0xACE0D0` (site `0xACE1F5`), after slot +0x24 under the same success check; per stair group it looks the record's object up (`0xC6DE30`, on this lot), creates a new Stairs on a miss (`0x76D190`) and writes the new id into the record, then binds routing slots (`0xB201A0`); `0x835110` reruns it (save `0xC6BCC0`, routing build, bulldoze) and would make a third copy if the manager copy were dropped | none: keeping the manager copy is right | - |
| G3 | Can Sims use stairs after the drop? | needs runtime | the kept copy is a full Stairs (OnStartup adds its portal component, `0xB201A0` bound its routing slots) [verified]; use not observed | - | a Sim climbs stairs on a paged-in lot (no `routefail` naming Stairs) |
| G4 | 3 unpaired Stairs on IP `0x08F3005343EB3F30` (§35) | inferred cause | no class derives from `Stairs`, `StaircaseSpiral*` is a `GameObject` [verified]; `0xB22B00` puts groups with node+0x15 < node+0x18 on a delete list (`0xB1EC90` -> `0xB1E2B0`) [verified the branch, inferred that it deletes the group's Stairs]: in vanilla the layer's extra Stairs are deleted there, on a born lot the layer comes later and they stay with no record | not fixed (handoff: destroy layer Stairs no record names) | p2x rerun9 ip `arch-twins ... unpaired Stairs@L..` |
| G5 | Hidden native-only objects (§22/§33) | open, gaps A | gaps A (`gaps/a-catalogue-1205`) had no commit at audit time | - | gaps A's catalogue |
| G6 | ObjectSpawner alarm phase | **verified, equal in distribution** | the spawner alarm is set in `OnStartup` with a random delay and never saved; vanilla re-randomises it on every load, so a page-in only delays the first spawn by the page-in time | none | - |
| G7 | FuturisticWall random theme | **verified, random-equal** | the theme is drawn only in `LoadWorldBuilderData`, a theme stored in the data wins; the replay calls it as EA does (and G1 keeps the data keyed) | none | - |
| G8 | Houseboat hulls in the save while docks were born (§30) | inferred, pins complete | a hull is made out of world and placed at the gangway slot, found again only through world-builder data [verified]; native 1 / script 2 on the dock suggests the hull is not in the dock's layer [inferred], so it loads with the world; NPC port moves only use ports with a gangway [verified]; p2t pins `Houseboat`/`Gangway` (base-type walk) keep every dock with a hull loaded | none (p2t) | per hull: `hull id lotCurrent hbLot gangwayAlive` if a dock is ever born again |
| G9 | Household rules: twin drop on a move-in lot | **bug, fixed** | `Lot.MoveIn` pre-hook pages in before EA's body, the check (drop, replay) runs frames later with `Household` set; the drop skipped it, so a household home kept duplicate Stairs | drop runs there too (in-use copies stay); source check + mutation (f4acbe7d9) | - |
| G10 | Household rules: move-in page-in that fails (-7) | **needs runtime, logged** | the retry after EA's body finds `Household` set and refuses forever (never touched): the household would live on a lot without its layer [inferred rare: Play Flow and the fill page vacant lots first] | diag only (0236df616) | `cloudedborn: household-born lot=0x.. tries=N` must never print |
| G11 | Replay / spawn household rules | verified | the replay runs only on lots the mark found cloudable (no household, no Sim) or a move-in lot whose result equals vanilla; `CbForceSpawn` and `CbClearEnsure` skip household lots; unknown scope counts as household (counter 1958) | none | - |
| G12 | GoHome route failures after the IP reload (§30) | inferred | entering a houseboat lot needs the hull, then a gangway, ladder or boat (`SimRoutingComponent`) [verified]; a missing hull/gangway breaks GoHome; the run's cause not proven | none (p2t pins) | on a GoHome routefail: `LotHome.IsHouseboatLot / hull / gangway` |
| G13 | Spawns on several lots, manifest + save | verified by code | kept spawns, hidden and arch lists are per lot (`sCbKept/sCbHidden/sCbArch[id]`), spawns ride in the save, manifest rows are per lot | none | game 3 shows >= 2 `kept lot=` lines when the harness spawns on 2 lots (no queue does yet) |
| G14 | World file changed between save and load | verified by selftest | `CloudedCore.ReloadPlan` refills born rows on size/time change, unknown facts refill (selftest); no queue key swaps a world file | none | MANUAL |
| R1 | Re-cloud never ran end to end | needs runtime | rc1h not run | - | `recloud-rc1h-1204` |
| R2 | `RcOut` walk cost | partly fixed, needs runtime | rc1f census walk gone (`LotCount`/`LotObject` reuse); still per page-out: `RcBuildStatics` reflection over all types, `RcSeed`/`RcPageSet` world walks [inferred tens of ms to 1-2 s] | handoff: build statics once per world | `recloud stage=seed` -> `write` ms |
| R3 | Clouded task after reload | verified ok | task per world epoch, old task clears only its own epoch (e44774c08); race: epoch read at first run, not at creation [inferred rare] | handoff: pass the epoch to the task | - |
| R4 | NPC homes excluded everywhere | **bug, not fixed here** | `RecloudDecide` never checks `Occupied`; the NPC-home check is a Sim's `LotHome`, and only Sims in the world are listed: an NPC home with no resident instantiated passes `recloud` and `recloud:<id>` | handoff: add the occupied fact to both rule arrays + mutation | - |
| R5 | D3: page in before save | **bugs, not fixed here** | `RecloudSavePageIn` yields (`Sleep(0)`) before EA sets save-in-progress: a queued re-cloud can run and the lot saves as an empty shell; a check finishing in the yield removes its lot and the indexer throws (remaining lots skipped); `ClPrune` keeps 5 manifests and `ClPrunePages` can then delete a page an older save still needs [inferred] | handoff: saving flag checked in `RcStep`, `TryGetValue`, never prune a manifest with a `CL_PAGED` row | - |
| R6 | Re-cloud household rules | verified | `RecloudDecide`: active lot, home, property, near household / selected Sim, unknown = household, per-object Sim refusals; `HouseholdToo` never applies | none | - |

## 39. Gaps B + C merged: one diagnostic build and queue (2026-12-05, built, not run)

Branch `gaps/bc-1205` = `gaps/clouded-1205` + B (collect-all, section 37) + C (audit, section 38). Build `ts3fixes.clouded-gapbc-1205` (`--on kCloudedBorn,kCloudedVacant`, builds.json read-back true/true); native stays `native.clouded-p2h-1205` (no native change). Queue `clouded-all-gapbc-1205` (SV + BP + IP, soft steps, summary line) adds the gap-C checks: `household-born lot=` forbidden (G10), `arch-twins ... wbd=` required (G1), the `arch-twins ... unpaired` line (G4, IP 3F30 classes) and `routefail` lines naming a paged-in born lot (G3) are listed by `clouded-digest.ts` (soft, not gated: the queue has no soft log rule). Not armed.
## 36. Catalogue: what EA creates, re-creates or changes when a lot loads (2026-12-05, static, nothing built)

Sources: headless Ghidra decompile of TS3W.exe Steam 1.67 (REA could not start its Ghidra client) and the decompiled Steam 1.67
script DLLs (Sims3GameplaySystems, Sims3GameplayObjects, Sims3StoreObjects, SimIFace, UI, ScriptCore, ~9,700 files). Machine-readable
copy: `docs/data/clouded-lot-load-creators.json`. Ledger: V-660-10..12, I-660-17..21 (I-660-13 now verified). Rules: **WF** world file
is the source; **REC** engine re-creates from a record, pair by record id; **ENG** engine-only, never in the layer, keep; **RP**
script re-creates or fixes, skip on a born lot and replay on the lot's objects after page-in (§27); **SPAWN** keep beside the layer
(§17, §22); **PIN** never cloud.

### 36.0 Hook -> rule (classify by behaviour, for a runtime type classifier)

A classifier inspects each object's type (reflection, cached per type) and takes the first matching row; any world-start hook it
does not know pins the lot (fails closed). EP, store and mod CC types get the rule of the hook they carry, not of their name.

| # | Hook (how EA reaches the object) | Detect | Replayed by a page-in? | Rule |
|---|---|---|---|---|
| H1 | native build-manager record (§36.1): helper kinds of `0x76D190` | type is `Stairs`, `Pool`, `Platform`, `LotPond` (closed native set, V-660-11) | no: created at born load | REC (`Stairs`/`Pool`/`Platform`), ENG (`LotPond`) |
| H2 | `IHasWorldBuilderData` (`WorldBuilderData.StartupComplete`) | interface | yes, by the §27 replay | RP |
| H3 | static PostWorld*/PostLoad* method in the `PostWorldInitializers` XML (I-660-20) | declaring type (or a base) has a static method of that name family no C# calls | only when listed in the §27 replay | known per-object fix-ups (§27, §36.2): RP; any other: PIN |
| H4 | instance `OnStartup` / `OnLoad` / `OnCreation` / `OnLoadFixup` override | declared override below `GameObject` | yes, the page-in's script init runs them (I-660-21) | WF (self-replaying); children they make are not layer content |
| H5 | `World.OnWorldLoadFinishedEventHandler` (or other world-start event) subscriber | subscriber's declaring type present on the lot | no | EA: none touch lot objects; unknown subscriber: PIN |
| H6 | manager list with a lot pick (`ObjectSpawner` subclasses, `TrySpawn*` on a random community lot: `WeatherStone`, `TimePortal`; `WildHorsePool`) | base `ObjectSpawner`; static spawn on a lot pick | n/a (runs live) | spawner lots: §27 conditions; spawns on a born lot: SPAWN; lot picks should skip born lots |
| H7 | lot-bound or cross-lot identity (`ICanExistNotOnLot`, `Houseboat`/`Gangway`, `RabbitHole`, `IRoleGiver`, `Vehicle`, `BikeRack`, `TombRoomMarker`, `ElevatorInterior`/`BuildableShell`, venues, NPC homes) | interface / base type | partly | PIN (§27 list) |
| H8 | live-mode or future-world lot passes (`CauseEffectService`, `FutureDescendantService`, `SeasonalLotMarker.UpdateSeason`, `PlaceLotWizardCheck`, `WaitForLotLoad`) | world type / marker type on the lot | no | PIN on future worlds; seasonal markers RP; target lots paged in first |
| H9 | ensure-by-interface: `Lot.EnsureLotObjects` (`Lot.cs:6368`, per type `:6453`) counts the lot's objects of an interface and creates (or destroys) to a target count, by lot type (§36.5.1) | type implements `IMailbox`, `IResidentialTrashCan`, `IResidentialHouseboatTrashCan`, `IHelm`, `IPostBox`, `IResortFrontDesk`, or is `SeasonalLotMarker` / the houseboat jig | yes: `CbPageIn` runs it after script init (§13.2, §14.3) | WF for the layer copy; the born-lot placeholder EA makes is ENSURE: destroy unused before page-in, re-run after init |

H3 detection by target type (§36.5.2): a world-start initializer reaches lot objects through `Queries.GetObjects<T>()`, so a born
lot's objects of `T` are skipped at world start and need the replay; the classifier keys on `T` (often an interface, e.g.
`ITreasureSpawnableObject`, `IPartOfCookingProcess`, `IDataDrivenObject`, `IHasFootprintOnWorldLot`, `IArtPedestal`), not on the
class that declares the initializer.

### 36.1 Native lot load (who makes objects)

Order [verified]: `Lot_FinishLoad 0xACF170` -> architecture load `0xACA060` via `0xACBC90` (deck/foundation and basement layers,
terrain, partitions `+0x298`, roofs `+0x2AC`, ceilings `+0x2B0`, modular stairs `+0x2B4` data `0xB23080`, stilted foundations
`+0x2B8`, pools `+0x2BC`, platforms `+0x2C0`, curved pools `+0x2C4`, ponds `+0x2C8`, fireplaces, compositors, rugs `+0x2D8`, rain
puddles, sea life `+0x2E4`; manager table from `0xAC9B10`) -> `Lot_LoadObjectLayer 0xACE0D0` (slot `+0x24`, our born skip; then
fix-up `0xAB5130`, `Lot_AddLotObjectsToScene`, then **the modular stairs manager `0xB22B00(0)`**) -> partitions `0xB552B0`, rugs
`0xC09FC0`, pools `0xB6E4F0`, platforms `0xB587D0`, sea life -> floors `0xA952C0` -> ponds `0xB675F0` -> old-version fix-ups
(`0xAC72E0`, `0xACF080`, `0x834DC0`) -> `0xACE220`, `0xAB69F0`, lot-loaded message `0x421EECC`.

Only one function makes the native "helper" objects, `0x76D190`, and it has five callers [verified, V-660-11]:

| Class (managed) | Native kind | Creator | Record (pairing key) | Rule |
|---|---|---|---|---|
| `Stairs` (modular stairs) | `StairsHelper` | `0xB22B00` inside `Lot_LoadObjectLayer` (also `0xB229A0`) | stair record in the `+0x2B4` manager map, object id at record `+0x78` | REC |
| `Pool` | `PoolHelper` | `0xB6D8F0` (finish load; partition refresh) | pool room id -> object id (`existingPoolObjects`) | REC |
| `Platform` | `PlatformHelper` | `0xB57F20` (finish load) | platform room id -> object id (`existingPlatformObjects`) | REC |
| `LotPond` | pond helper | `0xB66910` (finish load) | pond record | ENG (kept, §16) |
| `PoolLadder` | layer object | layer; `0xB6D8F0` removes ladders not on a pool | ladder id | WF |
| `StaircaseSpiral*`, every other buy object | - | layer | - | WF |

Every creator does create-if-missing: look the record's stored id up, create a fresh helper when the lookup fails, store the new
id. On a born lot the lookup fails (layer skipped), so the record now owns a fresh object; the page-in loads the layer copy with the
old id, which no record owns. **This is the twin of §30/§31, and the creator of `Stairs` is the stairs manager in the object-layer
step itself, not a finish-load manager** (I-660-13 closed).

**Page-in rule for REC (replaces the §31 position pairing):** exact by record, two options. (a) Drop, after the layer load, every
layer object of the helper kind that no record of the lot's manager points to (native walk: stairs map `+0x20`/`+0x24`, next
`+0x80`, id `+0x78`; pool/platform maps by room). It also removes I-660-16's orphans, which position pairing cannot. (b) Better
(vanilla identity): on a born lot let `0xACE0D0` skip `0xB22B00`, and have the finish load skip `0xB6E4F0` / `0xB587D0`. The
page-in then runs them after slot `+0x24`, so the records find the layer copies by id and create nothing. The cost of (b) is that a born
lot has no stairs, pool or platform portal before its page-in. Nobody routes there, because the mark refuses lots with Sims or refs. Both rest on I-660-17
(the layer copy carries the record's id); (b) also needs the partition refresh (`0xB6E520`) not to run the pool manager before the
page-in [inferred]. The 3 unpaired IP `Stairs` (I-660-16) are explained by I-660-18 (layer helpers with no live record).

### 36.2 Script side (load, world start, live mode, per-object)

`World.OnWorldLoadFinished` subscribers change no lot objects [verified]. The `PostWorldInitializers` list is an XML resource
(`InWorldState.cs:235`, `Initializers.cs:261`), not in the decompiled code; members below are the static PostWorld*/PostLoad*
methods no C# calls [membership inferred, I-660-20]. New (not in §27) [verified unless marked]:

| Class | Method (file:line) | Trigger | Effect on lots | Rule |
|---|---|---|---|---|
| `SeasonalLotMarker` | `PostWorldLoad` -> `UpdateSeason` (`SeasonalLotMarker.cs:1172`, `:809`) | PWI, EP8 | adds/removes seasonal item sets, moves or destroys intersecting objects, other-lot objects to that household's inventory | RP: `UpdateSeason(false)` after page-in; PIN if a household object can move |
| `Lot.PostWorldLoad` | `LotManager.cs:904`, `Lot.cs:3957` | PWI | lot metadata, houseboat parenting, street parking, room cache | RP per lot (EA's own add-lot path `LotManager.PostLoadLot` `:913` is the model) |
| `GameObject.PostWorldLoadDeleteInvalidObjects` | `GameObject.cs:3626` (+15 `OnLoad` registrants) | PWI | destroys objects whose pack data is gone | RP (same check at page-in) |
| `TreasureSpawnPoint` | `PostWorldInit` `:245` | PWI, new game | destroys duplicate treasure at a spot | RP |
| `ZombieDanceTimeOut`, `Scrap` | `PostWorldStartup` `:38`, `PostLoadWorldFixup` `:203` | PWI, save | destroy orphan stereo targets / scrap | RP |
| `TubeElevator`, `ElevatorInterior` | `:573`, `:937` | PWI | shaft state, route portals (no objects) | RP per lot (`ElevatorInterior` already a pin) |
| `BuyModeSuite` | `PostWorldFixup` `:1069` | PWI | modular unit piece swaps [inferred] | RP |
| `TombRoomManager` | `PostWorldStartup` `:985` | PWI | per-lot tomb room manager, fog rooms | PIN (already) |
| `Crib`, `BarProfessional`, `BikeRack`, `PoolBar`, `StereoCommunity`, `VelvetRopes`, `HorseJump`, `SlidingBookcase`, `MinorPetBirdLarge` | PostWorld* | PWI | state, slots, portals | RP (state) |
| `TimePortal` | `PostWorldInit` -> `TrySpawnTimePortal` (`TimePortal.cs:2093`, `:2289-2329`) | PWI + timer, EP11 until intro done | portal out of world, placed near the home mailbox or a random community lot | SPAWN; a portal on a born lot is not seen by the exists check -> duplicate: page in the chosen lot first or leave born lots out of the pick |
| `CauseEffectService` | `PostFutureWorldLoadProcess` (`CauseEffectService.cs:633`) | live mode, future world | spawners repopulated, helper created, `CleanUpForMoving` on every lot, statues | PIN on future worlds (as §27 spawners) |
| `FutureDescendantService` | `:1158`, `:1822` | live mode, future world | descendant houses on lots [inferred] | PIN on future worlds |
| `LiveModeState.WaitForLotLoad` | `LiveModeState.cs:277` | live mode | waits for the active Sim's lot objects | page that lot in first (a save on a born lot would wait) [hang inferred] |
| `InWorldSubState.PlaceLotWizardCheck` | `:490` | live mode, new EP on an old save | places new venue lots onto target lots | page targets in first |
| `RabbitHole` | `OnLoad`/`OnCreation` -> door jigs (`RabbitHole.cs:4834`, `:4867`) | per object | creates `RabbitHoleDoorJig` per door slot; layer jigs destroy themselves in `OnLoad` when `sGameLoadedFromWorldFile` (`RabbitHoleDoorJig.cs:18-25`) | PIN (already); if lifted: drop layer jigs, the hole re-creates |
| `FirefighterPole`, `DrillHole`, `GnubbField`, `MusicBox`, `ToyBox`, `PetToyCrate`, `Bookshelf`, `ChickenCoopClassic`, `Vehicle` | `OnStartup` | per object | create child/jig/inventory objects when missing | RP (they run on the page-in's script init) |
| `ObjectSpawner` vacation pre-spawn, `WildHorsePool`, magic gnomes | timers | live | spawns | SPAWN (gnomes go to household lots only) |

Known and unchanged: §27's world-builder data, `Bed`, `Counter`, `ParkingSpace`, `MooringPost`, `TV`, spawner statics; `WeatherStone`
(§17); `Houseboat`/`Gangway` pins.

### 36.3 Native-only ("hidden") objects

The native count is the lot object vector `lot +0x14/+0x18` (`ClLotObjects`); the census compares it with the non-Sim objects
script sees. `WeatherStone` creates no child objects (effects, a state machine, fog emitters only during a summon). The hidden
objects are therefore lot-vector entries the census does not count. First candidate: a Sim on the lot, or an object a Sim carries,
because the census drops Sims only on the script side. Second: the §17.4 live-mode stone before `AddToWorld` (I-660-19). Which
code adds to `lot +0x14` is not traced.

### 36.4 Open, needs a run or a dump
1. I-660-17: layer twin ids equal the pre-create record ids (native record dump at page-in).
2. I-660-18: the IP unpaired `Stairs` have no record; rerun9 ip `unpaired` names.
3. I-660-19: identity of the hidden objects (dump the lot vector: vtable, proxy, Sim flag).
4. I-660-20: the `PostWorldInitializers` XML membership and order. Base game to EP8 now read from NRaas `OriginalPostWorldInitializers.xml` (§36.5.0, V-660-13); EP9-EP11 members (University, Island Paradise, Into the Future) still need the resource from the game package.
6. Per-pack coverage: done in §36.5 (static). Open: I-660-22..27.
5. I-660-21: whether page-in runs `OnLoad`/`OnStartup` like a world load. `RabbitHoleDoorJig` and the per-object creators above depend on it, and so does `sGameLoadedFromWorldFile` at page-in time. Partly answered by §14.3: the page-in binds proxies and the script init (`ScriptProxy.PostLoad`: `OnLoad`, `PlaceObjectOnLot`, `OnStartup`) runs in the next simulate pass [inferred there from Atlas docs/023 §9.8.2].

### 36.5 Per-pack pass by world type (2026-12-05, static, nothing built)

Sources: the decompiled Steam 1.67 script DLLs (Sims3GameplaySystems, Sims3GameplayObjects, Sims3StoreObjects; every EP and SP is
in these three), scanned by hook family rather than by class: static world-start methods, instance `OnStartup`/`OnLoad`/
`OnCreation` overrides, `World.On*EventHandler` subscribers, `Queries.GetObjects<T>` targets inside world-start methods,
`LotManager.AllLots` walks and random lot picks, and `IsFutureWorld` / `IsUniversityWorld` / vacation gates. Ledger: V-660-13..18,
I-660-22..27.

#### 36.5.0 The initializer list (H3 membership)

The NRaas source tree carries a copy of EA's `PostWorldInitializers` XML (`OriginalPostWorldInitializers.xml`, 188 `init` entries,
product tags up to EP08; read and cited, not copied). It confirms for base game to Seasons [V-660-13]: `WorldBuilderData.StartupBegin`
first, `StartupComplete` near the end; `LotManager.PostWorldLoad` (8th); `Mailbox.OnPostWorldLoad`; the 25 `Services.*.Create`;
`LotManager.CleanupObjectsNotOnLot`; `GameObject.PostWorldLoadDeleteInvalidObjects`; `ObjectSpawner.CheckAllObjectSpawnersPlacement`
then `ObjectSpawner.PostWorldInit`; `TombRoomManager.PostWorldStartup`; `SeasonalLotMarker.PostWorldLoad`; `WeatherStone.PostWorldInit`;
`RabbitHole.NukeZombieRabbitHoles`. It has no EP9-EP11 entries (`TimePortal`, `TubeElevator`, `CauseEffectService`,
`ImprovedProtestSituation`, `NPCMermaidManager.Startup`, `TreasureChestEP10.StartUp`), so their membership stays inferred (I-660-22).
`Lot.EnsureAllLotObjects` (`Lot.cs:6342`) and `WorldBuilderData.RemoveDataForDeletedObjects` (`WorldBuilderData.cs:526`, drops
world-builder data of every object guid without a proxy) have no C# caller and are not in the list [verified]; the second would
erase a born lot's world-builder data if anything ran it during a born game (I-660-23).

#### 36.5.1 H9: the ensure set ("mailbox-like"), by lot type

`Lot.EnsureLotObjects(bRecheck, import)` (`Lot.cs:6368`) is run by `LotManager.PostLoadLot` (`LotManager.cs:921`) after each lot
load, by `Lot.SetLotType` (`:3563`), `Bulldoze` (`:6599`), lot import (`:8730`), Edit Town placement and `MailboxWall` delete
(`MailboxWall.cs:170`) [verified]. Per lot type it ensures [verified, `Lot.cs:6368-6447`]:

| Lot type (pack) | Ensured interface: instance, count |
|---|---|
| Residential (base) | `IMailbox` `MailboxColonial` 1 (not a post box); `IResidentialTrashCan` `TrashcanOutdoor` 1 |
| Residential, future world (ITF) | `MailboxFuture` 1, `trashcanOutdoorFuture` 1 |
| Residential houseboat (IP) | `MailboxHouseboat` 1, `IHelm` `Helm` 1, `IResidentialHouseboatTrashCan` 1, outdoor trash 0, houseboat jig (`EnsureHouseboatJigOnLot`) |
| Base camp (WA), dormitory, fraternity, sorority (University) | trash can 1; `IPostBox` 1: `PostBoxJobBoard`, dorm `jobBoardDorms` |
| Future base camp (ITF) | mailbox 1, trash can 1 |
| Resort (IP) | trash can 1; `IResortFrontDesk` `FrontDesk` at least 1 (never destroys extras) |
| Festival (Seasons) | `SeasonalLotMarker` 1 |
| Other commercial | none (counts 0, so extra mailboxes / trash cans / post boxes are destroyed) |

Rule: on a born lot the count sees no layer objects, so EA creates a placeholder (§13.2 saw mailbox + trash can); the page-in
already removes unused placeholders and re-runs the ensure after script init (§13.2, §14.3). The resort desk, helm, houseboat jig
and festival marker have the same mechanism and the same fix [inferred: not seen in a run, no IP/Seasons festival lot was born yet].
Note the destroy branch: a commercial lot whose layer holds a mailbox loses it only when the ensure runs after its layer is in.

#### 36.5.2 H3 targets: types the world-start initializers enumerate

A world-start initializer sees only loaded objects, so each `T` below is skipped on a born lot and must be replayed (RP) at page-in or
the lot pinned. From the static hook bodies (one level of same-file callees) [verified unless marked]:

| `T` (enumerated) | Initializer (file:line) | Effect | Rule |
|---|---|---|---|
| `ObjectSpawner` (all spawner subclasses: pets, seasons, IP marine, ITF cause-effect) | `ObjectSpawner.PostWorldInit` `:330` (vacation pre-spawn rolls); `CheckAllObjectSpawnersPlacement` `:677` | spawns, placement flag | SPAWN / RP placement flag |
| `ITreasureSpawnableObject`, `TreasureSpawnPoint` | `TreasureSpawnPoint.PostWorldInit` `:245` | destroys duplicate treasure | RP |
| `IPartOfCookingProcess` | `CookingProcess.PostWorldRecipeCheck` `:555` | recipe validity | RP |
| `IDataDrivenObject` | `GameObject.ValidateDataDrivenObjects` `:6219` | destroys invalid data objects | RP |
| `IHasFootprintOnWorldLot` | `GameObject.FixupObjectsWithFootprintsOnWorldLot` `:6277` | hidden flags | RP |
| `IArtPedestal` | `UberBoxPedestal.AdoptObjects` `:115` | interactions on displayed object | RP |
| `Urnstone` (graveyards, mausoleums, SN) | `SimDescription.Find` `:6293`, `GameStates.PostLoadEditTownFixup` `:2361` | dead Sims are found only through loaded urnstones | H7 PIN (already) |
| `Plant`/`Soil`, `PetToy`, `HotTubBasin`, `FirefighterPoleRim`, `Book`, `PetFood`, `Scrap`, `RabbitHole` | `CleanupGardeningObjects` `:3000`, `ClearInvalidToys` `:216`, `CleanupMissingHottubBasins` `:11`, `CleanupOrphanedRims` `:36`, `DeleteBadWorldbuilderBooks` `:256`, `PetFoodFixup` `:122`, `PostLoadWorldFixup` `:203`, `NukeZombieRabbitHoles` `:4932` | destroy orphans; partners sit on the same lot | RP (born lots are whole, so no false orphan) |
| `Counter`, `BarProfessional`, `PoolBar`, `Crib`, `TV`, `StereoCommunity`, `MinorPetBirdLarge`, `VelvetRopes`, `BikeRack`, `ParkingSpace`, `MooringPost`, `Vehicle`, `FishTank`, `DigitalFishTank`, `HoloGraphicPlantObject`, `ClothingPedestal`, `BuffetTable`, `SculptingStation`, `KeystonePanel`, `HorseJump`, `SeasonalLotMarker`, `TableEnd` (bed) | their PostWorld*/PostLoad* (§36.2) | state, slots, portals, adventure reset | RP (§27 list) |
| `GameObject` (every object) | `RoutingComponent.PostWorldLoad` `:1140`, `ValidateAllReferenceListsAndUseLists` `:6240`, `LotManager.CleanupObjectsNotOnLot` `:2631` | routing init; prunes reference lists to missing objects; world-lot strays | RP; a loaded object's reference to a born-lot object is pruned (the mark refuses lots with refs) [inferred] |

#### 36.5.3 Per pack

| Pack | Feature | Entry (file:line) | Hook | Rule | Page-in replays | V/I |
|---|---|---|---|---|---|---|
| ITF | Oasis Landing world gate | `GameUtils.IsFutureWorld` in `CauseEffectService.PostWorldInit` `:389` (Sims only), `PostFutureWorldLoadProcess` `:633` (`AllLots` `:670`, creates sky VFX holder `:686`) | H8 | PIN on future worlds | no | V |
| ITF | future descendants' homes | `FutureDescendantService.BuildAvailableLotLists` `:1733`, random commercial lot `:1860` | H6/H8 | born lots out of the pick, or PIN future worlds | no | V |
| ITF | time portal | `TimePortal.PostWorldInit` `:2093`, random community lot `:2329` | H6 | SPAWN; pick skips born lots | no | V (PWI membership I) |
| ITF | hover train, stations, tube elevators | `HoverTrain` (`ICanExistNotOnLot`), `HoverTrainStation` (`RabbitHole`, `IHasWorldBuilderData`), `TubeElevator.PostWorldInit` `:573` | H7, H2, H3 | PIN / PIN / RP | partly | V |
| ITF | plumbots, bot station | Sims; `BotMakingStation` `OnStartup` | Sims refuse the mark; H4 | WF | yes | V |
| ITF | future mailbox / trash, future base camp | `Lot.cs:6368` | H9 | ENSURE | yes | V |
| University | dorm, fraternity, sorority lots | `Lot.cs:6368` (`jobBoardDorms`, trash) | H9 | ENSURE | yes | V |
| University | dorm mailboxes | `Mailbox.OnPostWorldLoad` `:2366` (University world type branch) | H3 | RP (`CbMailboxFixup`) | yes | V |
| University | campus rabbit holes, ServoBot arena | `RabbitHole`; `ServoBotArena : ShowVenue` | H7 | PIN | partly | V |
| University | orientation, protests, mascot | `OrientationSituation.PostWorldLoad` `:282`, `ImprovedProtestSituation.PostWorldLoad` `:2652`, `MascotIntroSituation.PostWorldInit` `:448` | H3 (alarms) | situations start live; protest banners created live | n/a | V (PWI membership I) |
| Seasons | festival lots | `Lot.cs:6444` ensures `SeasonalLotMarker`; `SeasonalLotMarker.PostWorldLoad` `:1172`; marker is `IHasWorldBuilderData` | H9, H3, H2 | ENSURE + RP `UpdateSeason` | yes | V |
| Seasons | holiday lights, leaves, snow | `HolidayHouseLights.PostLoadInit` `:346` (`GetValidLots` `:430`); `SeasonsManager.DropLeaves` `:2344` (native per lot id) | H8 | engine per-lot call; a born lot misses one leaf/lights tick [inferred: cosmetic] | no | V / I |
| Seasons | gnomes, umbrellas, wildflowers | `SeasonalGnome.PostWorldInit` `:19`, `Umbrella.StartUp` `:994`, `Wildflower.PostWorldInit` `:308` | H3 | listeners only, no lot objects | n/a | V |
| Supernatural | graveyards, mausoleum urns | `Urnstone` (§36.5.2), `Urnstone.HandleWorldBuilderDeaths` `:3359` | H7 | PIN | partly | V |
| Supernatural | zombie dance stereo | `Lot.AddZombieDanceStereo` `:6219` from `UpdateNumZombiesOnLot` `:8406`; `ZombieDanceTimeOut.PostWorldStartup` `:38` | H6 (live), H3 | SPAWN; RP | n/a | V |
| Supernatural | magic gnomes, evil gnome, lunar cycle | `MagicGnome*.PostWorldInit`, `EvilMagicGnomeUtil.PostWorldInit` `:59`, `LunarCycleManager.CreateLunarCycle` `:76` | H3 (alarms), H6 | gnomes go to household lots only | n/a | V |
| Supernatural | ley lines, fairy houses | no script class for ley lines (grep); `FairyHouse` has only `OnCreation`/`OnStartup` | WF/ENG; H4 | WF | yes | I (ley line = world/engine only) |
| Pets | wild horses, unicorns, strays, NPC animals | `WildHorses.FindGoodLot` `:285`, `UnicornPool.StartSpawnAlarm` `:275`, `StrayPets.Startup` `:69` + `StrayPetHelper` `:126`, `NPCAnimal.GetRandomLotToVisit` `:530`; `PetPoolManager.PostWorldLoadStartup` `:55` (descriptions) | H6 | SPAWN; picks skip born lots | n/a | V |
| Pets | horse jumps, pet toys, pet food | `HorseJump.PostWorldLoadStartup` `:1316`, `PetToyCrate.ClearInvalidToys`, `PetFood.PetFoodFixup` | H3 | RP | yes (§27 path) | V |
| Showtime | venues, stages, SimFest | `ShowVenue : RabbitHole`; `NPCShowManager.CreateNPCShows` `:82` (alarm) + `CreateNPCTipsPerformer` `:107` (`AllLots`); `SimFestManager.Startup` `:22` | H7, H6 | PIN; picks skip born lots | n/a | V |
| Late Night | apartments, penthouses | `ShellWithDoor.PostLoadFixup` `:16`, `HybridShellWithDoorAndRabbitHole.PostLoadFixup` `:97`, `BuildableShell.PlaceDoor` `:599` (creates the shell door), `ElevatorInterior.PostWorldLoadFixup` `:937`; penthouse `MailboxWall` | H7, H3, H9 | PIN (already) | partly | V |
| Late Night | subway, celebrity, bars, velvet ropes | subway is a `RabbitHole` (`ISubway`); `CelebrityManager.PostWorldLoad` `:710` (Sims only); `RolePaparazzi` lot pick `:402`; `BarProfessional`, `PoolBar`, `VelvetRopes` | H7, H6, H3 | PIN / skip born / RP | partly | V |
| Island Paradise | resorts | `Lot.cs:6441` front desk; `ResortManager.DailyUpdate` `:2437` (`AllLots`, live trash piles `:3696`) | H9, H8 | ENSURE; live pass skips born | partly | V |
| Island Paradise | houseboats | `Lot.cs:6436-6439` (mailbox, helm, trash, jig); `Houseboat`/`Gangway`; `MooringPost.PostWorldLoadFixup` `:41` | H9, H7, H3 | PIN (already) | partly | V |
| Island Paradise | hidden islands | `UnchartedIslandMarker` (`IHasWorldBuilderData`, `GetRandomLotWithDiscoveryType` `:422`) | H2, H6 | RP; discovery pick skips born | yes | V |
| Island Paradise | dive lots, mermaids, treasure | `NPCMermaidManager.Startup` `:290` (alarm, requests on lot entry); `TreasureSpawnPoint`, `TreasureChestEP10.StartUp` `:388` (listener), `MarineLifeSpawner.GameplayInit` `:163` (data) | H6, H3 | Sims only; RP | n/a | V (PWI membership I) |
| Island Paradise | lighthouse | no script class (grep); a rabbit hole or deco [inferred] | WF / H7 | WF | yes | I |
| World Adventures | tombs, hidden rooms | `TombRoomManager.PostWorldStartup` `:985`, `TombRoomMarker` / `HiddenRoomMarker` (`IHasWorldBuilderData`), `KeystonePanel.PostWorldLoadAdventureFixup` `:215`, `TombObjectData` / `AdventureComponent` / `TreasureComponent` / `DonatableComponent` data loads | H7, H2, H3 | PIN (tomb lots) | partly | V |
| World Adventures | base camps, rabbit holes, travel | `Lot.cs:6368` (post box, trash); `RabbitHole`; `Passport.OnWorldLoadFinished` `:995`, `MiniSimDescription.PostVacationWorldFixUp` `:761` (descriptions) | H9, H7, H5 | ENSURE / PIN / none | partly | V |
| Ambitions | services, carpools, firefighter poles, scrap | `Services.PostWorldLoadStartup` `:101` + 25 `Services.*.Create`; `CarpoolManager.PostWorldFixup` `:928`; `FirefighterPoleRim.CleanupOrphanedRims` `:36`; `Scrap.PostLoadWorldFixup` `:203`; `ConsignmentRegister.Startup` | H3 | service NPCs only [inferred]; RP for rims/scrap | n/a / yes | V / I |
| Generations | parties, sleeping bags, imaginary friend | `TeenParty`, `BonfireParty`, `VideoGameLANParty`, `TailgatingParty` PostLoadFixup; `SleepingBagUtil.Startup` `:31`; `OccultImaginaryFriend.PostLoadFixUp` `:1749` | H3 | situations / Sim state, no lot objects | n/a | V |
| Store | fountain, fryer, veggie stand, ice cream, oven, voodoo doll | `World.OnObjectPlacedInLotEventHandler` subscribed in their `OnStartup` (`ChocolateFountain.cs:1469`, `IndustrialOven.cs:1922`, `FruitVeggieStand.cs:609`) | H4 | WF (self-replaying) | yes | V |

#### 36.5.4 Mailbox-like items (vanilla re-creates or fixes at world or lot start), per pack

- Base: mailbox, outdoor trash can (H9); `Mailbox.OnPostWorldLoad` prune (H3); orphan cleanups (soil, hot tub basin, books, data-driven objects).
- WA: base-camp post box and trash can (H9); keystone panels reset (H3); tomb world-builder data (H2).
- Ambitions: firefighter pole rims and scrap cleanups (H3).
- Late Night: shell doors (`BuildableShell.PlaceDoor`), penthouse wall mailbox (H9 via `MailboxWall`), elevator portals (H3).
- Generations: none on lot objects.
- Pets: horse-jump links, pet toys, pet food cleanups (H3).
- Showtime: none on lot objects (venues are rabbit holes).
- Supernatural: zombie-dance stereo (live, `Lot.cs:6219`); urnstone-held dead Sims (H7).
- Seasons: festival `SeasonalLotMarker` (H9) and its season item sets (H3 `UpdateSeason`).
- University: dorm / Greek-house job boards and trash cans (H9); dorm mailbox branch (H3).
- Island Paradise: resort front desk (H9, never destroyed), houseboat mailbox, helm, trash can and jig (H9), duplicate treasure (H3).
- Into the Future: future mailbox and trash can (H9); time portal re-placement (H6); future-world lot pass (H8).
## 40. Offline world scan: every installed world against the current mark rules (2026-12-05, static, gaps D, calibrated)

Tool `tools/clouded-world-scan.ts` (self-check: synthetic object list, key table, lot record, class rules), output
`docs/data/clouded-world-scan-1205.csv` (world, lot id, kind, venue sub type, objects, would_born, first reason, unseen classes),
seen-class list `docs/data/clouded-seen-classes-1205.txt` (308 leaf names from every `marked/kept/foreign/arch/refused` line of the
SV/BP/IP clouded logs; lines are cut at 470 chars, so it is a lower bound). Formats and rules: tool header. Lot classes come from
the lot object list `0x4D1A5589` -> key table `0x05ED1226`/`0xF0B54D` -> OBJK `scriptClass` [verified on file]; lot type and
(from record version 43) venue sub type from the lot record [verified: the 46 lots the game refused as purchasable decode to 18
venue types, the 207 other refused lots never to one of them]; occupancy from the world script stream's `Household.mLotId`.

**Installed worlds (Steam):** Sunset Valley, Al Simhara (Egypt), Champs les Sims (France), Shang Simla (China), Twinbrook,
Bridgeport, Appaloosa Plains, Starlight Shores, Moonlight Falls, Sims University, Isla Paradiso, Oasis Landing, plus EA's
`GPE8_Future` and `SWE7UniversityTest` dev worlds. Generations and Seasons ship no world. **Not installed** (no file under the
install or `InstalledWorlds`, which holds only our generated Atlas worlds): Riverview, Barnacle Bay, Hidden Springs, Lunar Lakes,
Lucky Palms, Sunlit Tides, Monte Vista, Aurora Skies, Dragon Valley, Midnight Hollow; no other CAW world. They need a download first.

| World | lots | would born | venue? | no | agreement with the game mark | world-type flag |
|---|---|---|---|---|---|---|
| GPE8_Future | 31 | 0 | 0 | 31 | no mark log | future / v2 key tables not decoded |
| Sunset Valley | 92 | 22 | 13 | 57 | 56 of 58 (96.6%), 13 venue unknown | - (record v32: no venue sub type) |
| SWE7UniversityTest | 19 | 0 | 0 | 19 | no mark log | future / v2 key tables not decoded |
| China | 54 | 16 | 15 | 23 | no mark log | vacation (v38: no sub type) |
| Egypt | 51 | 10 | 3 | 38 | no mark log | vacation: `ObjectSpawner` pin kept |
| France | 60 | 26 | 5 | 29 | no mark log | vacation |
| IslaParadiso | 119 | 38 | 0 | 81 | 101 of 103 (98.1%) | houseboat flag (v69) refuses 10 lots |
| Oasis Landing | 65 | 0 | 0 | 65 | no mark log | future world: rule 12 refuses every lot |
| Twinbrook | 83 | 18 | 13 | 52 | no mark log | - |
| Bridgeport | 82 | 11 | 0 | 71 | 80 of 80 (100%) | - |
| AppaloosaPlains | 69 | 17 | 2 | 50 | no mark log | - |
| Starlight Shores | 73 | 13 | 0 | 60 | no mark log | - |
| Moonlight Falls | 83 | 22 | 2 | 59 | no mark log | - |
| Sims University | 56 | 12 | 2 | 42 | no mark log | university: no rule differs today [inferred]; dorms read venue? |

**Calibration (2026-12-05, `--logs`):** the offline verdict is compared per lot with the first `cloudedborn: marked|refused` line of the latest
run per world (SV p2 rerun19, BP and IP p2u rerun6; fixture `docs/data/clouded-marks-fixture-1205.csv`, 254 lots, checked by
`--self-check`). Agreement on lots whose venue is decidable: **Sunset Valley 56 of 58 (96.6%; 13 community lots have no venue sub type in
record v32: 10 refused, 3 marked, kept as `venue?`), Isla Paradiso 101 of 103 (98.1%), Bridgeport 80 of 80 (100%)**. First pass was 73% / 64% /
93%. Offline too generous: 0 lots in all three. The three causes and what fixed them:
- **NPC homes:** the `Household` record keeps `mLotId` at offset 13 in Sunset Valley and 21 in Isla Paradiso (layouts differ per world
  version): any u64 in the record head that equals a lot id of the world is the home [verified: IP 36 of 36 households].
- **Houseboat lots:** `World.IsHouseboatLot` is byte 6 from the end of a lot record of version 69 or later [verified: 10 of 119 IP lots, the
  10 the game refused as `houseboat`; 0 of 65 Oasis Landing, none in the 12 older record versions].
- **Rabbit holes, houseboats, gangways, vehicles:** they are not (all) in the lot object list. (a) Script stream records that reference
  the lot's `Lot` record and are GameObjects (a bookstore rabbit hole on a plain community lot) [verified]; (b) a key block holds several
  products: the block of a mooring post also names the Gangway and the Houseboat, so every product of a block counts [verified on the IP
  docks; over-approximate by design, a block can span neighbours].
- **World-builder pin:** Sunset Valley has no `WorldBuilderDataObject` yet the game lifted all 12 wb pins; any `WorldBuilder*` record in the
  script stream now counts as data [inferred from that one world; the others hold the object itself].
Left (4 lots, offline too strict = the safe side): 2 Sunset Valley and 2 Isla Paradiso lots a script `Household` points at but the game
marked: likely households without Sims [inferred, not read]. `venue?` stays undecided: the 8 Sunset Valley lots are unknowable offline.

**Uncovered classes by gap A's hook table** (`docs/data/clouded-uncovered-by-hook-1205.csv`, 691 classes on lots the rules still let be
born; hook = text detection over the base chain below `GameObject`, `--hooks-out`; A's table `docs/data/clouded-lot-load-creators.json`,
§36; pack agent A2's branch `gaps/a2-packs-1205` has no commit past A's yet). Pins (rabbit hole, urnstone, role giver, vehicle, gangway,
mooring post, houseboat) are already pinned, so H7 and H8 classes never reach this list.

| Hook | classes | lots | rule |
|---|---|---|---|
| H1 native build-manager record | 1 (`Platform`) | 2 | engine-record: pair by record id (A) |
| H2 `IHasWorldBuilderData` | 126 (door/window frames, light and lamp mimics, `Fireplace+Chimney`, all with H4) | 121 | script-recreate, replayed by §27 |
| H3 static `PostWorld*`/`PostLoad*` | 2 (`Guitar` 7 lots, `PostBoxJobBoard` 2) | 9 | known: script-recreate if in the §27 replay list, else pin: **check both** |
| H4 `OnStartup`/`OnLoad`/`OnCreation`/`OnLoadFixup` override | 569 (trash cans, tubs, shelves, sinks, dressers, ...) | 161 | world file, self-replaying |
| H5 world-load subscriber | 0 detected | 0 | text rule finds none below `GameObject` [inferred: subscribers sit in managers, not objects] |
| H6 spawner | 16 (`FishingSpawner*` x15, `VisualEffectSpawnerFog`) | 21 | spawn-beside; `ObjectSpawner` lift already in the mark |
| none (no creator in the chain) | 94 (trees, plants, columns, `StoveExpensive`, a class named `Null`) | 116 | world file is the source, safe |
| **unknown** (class not in the decompiled tree) | **28, all `?product <id>`** (no OBJK class: `b85` 9 lots, `b87` 5, `98b44a` 4, `98b4c5` 4, `e4c` 3, `98b317` 3, 16 singles) | 29 | **pin until resolved** |

**Next surprises, ranked by lots affected:** (1) the 28 `?product` keys (29 lots: native-only or build objects; resolve their product to a
class, else pin the lots); (2) `Fireplace+Chimney` 20 lots (H2+H4; the chimney is made by the fireplace: A's engine-record question);
(3) `FishingSpawner*` 21 lots (H6; the Egypt and France vacation lots keep the `ObjectSpawner` pin, the rest need the spawn-beside rule);
(4) `Guitar` and `PostBoxJobBoard` (H3, 9 lots: confirm they are in the replay list); (5) `Platform` 2 lots (H1: pair by record id);
(6) door and window frames 40+ lots (H2, §27 replay, seen families); (7) the 4 lots the game marked with a household home: read their
households. Store worlds (ten) are still not installed: scan them once they are.

Next: run the three calibration worlds on the final mark build, then the store worlds; settle (1) and (4) before the default-ON decision.

## 41. Gap E: CloudedHooks classifier, pairing method, kept-spawn count (2026-12-05, built, not run)

Branch `gaps/e-classifier-1205` = `gaps/bc-1205` + gaps A, A2, D (gap D's offline scan section renumbered §40). Build
`ts3fixes.clouded-gape-1205` (`--on kCloudedBorn,kCloudedVacant`, builds.json read-back true/true); native stays
`native.clouded-p2h-1205`. Queue `clouded-all-gape-1205` (copy of gapbc, same steps and rules, plus a required
`cloudedhooks: type=` line; `cloudedhooks: disagree` lines listed, not forbidden, until reviewed). Not armed. Switches: none new
(the classifier is part of `cloudedborn`, default off).

### 41.1 Static answers
- **H3 membership [verified]:** the 1.67 `PostWorldInitializers` resource (`GameplayData.package`, type `0x0333406C`, instance
  fnv64 of the name, the only copy, no pack override) holds 227 actions, base game to EP11, 203 declaring types. Present: `TimePortal`,
  `TubeElevator`, `CauseEffectService` (EP11), `OrientationSituation`, `ImprovedProtestSituation`, `MascotIntroSituation` (EP9),
  `NPCMermaidManager.Startup` (EP10), `TreasureChestEP10.StartUp`. Absent: `MarineLifeSpawner.GameplayInit`,
  `WorldBuilderData.RemoveDataForDeletedObjects`. **`Lot.EnsureAllLotObjects` is in the list** (18th action), so V-660-17 was wrong
  for that half: it runs in every game and makes the mailbox / trash can placeholders the page-in already clears and re-ensures (§13.2).
  Resolves I-660-20 / I-660-22.
- **I-660-23 [verified]:** `RemoveDataForDeletedObjects` has no C# caller, is in no initializer list and no name string in TS3W.exe
  or a DLL. Nothing to guard.
- **Pairing (I-660-17/18) [verified, static]:** the born skip still reaches the managers' create step; `0xB1E2B0` destroys a
  delete-listed record's object (id `+0x78`) and erases the record. The 3 unpaired IP Stairs are delete-list objects whose records
  were erased at the born load, so their layer copies arrive with no record. Method (b), deferring the native creators on a born lot
  until the page-in layer load, keeps vanilla ids by construction and lets vanilla delete those 3; (a) needs native record
  enumeration and still re-creates ids. Chosen: (b). Not built (native; §41.4).
- **H9 [verified]:** `LotManager.PostLoadLot` runs `lot.PostWorldLoad()` then `lot.EnsureLotObjects()`; `CbFinish` already runs
  `EnsureLotObjects` after script init, so ensure counts follow vanilla. The classifier now names the ensure set.
- **Gap D product keys:** 27 of 28 `?product` keys are OBJK stubs with no script class (rocks, kelp, planters, signs, road grates,
  chimney tops): plain `GameObject`, no hook, WF. One (AppaloosaPlains) is in no installed package (store or CC): stays pinned offline.

### 41.2 Classifier (CloudedCore.ClassifyHooks, CloudedCensus.CldHooksOf)
Per type, cached: the chain below `GameObject` (declared world-start statics, `OnStartup`/`OnLoad`/`OnCreation`/`OnLoadFixup`
overrides, static constructor, assembly in the catalogue or not) and the interfaces. Matches, in order: H7 rabbit hole / urnstone /
role giver, H2 world-builder data (RP), CC fail-closed (any hook declared on a non-catalogue class: PIN), H1 REC (`Stairs`, `Pool`,
`Platform`) / ENG (`LotPond`), H3 (initializer classes: RP for the §27 replay set + `Mailbox` + `ObjectSpawner`, WHOLE for orphan
prunes, every other listed class PIN), H7 identity classes, H9 ENSURE, H3 targets (WHOLE), H4 (WF). First pinning match wins
(RP pins unless the mark lifts it). Logged once per type: `cloudedhooks: type=<T> hook=<H> rule=<R>[ pin=<key>]`; the old class
lists run beside it and log `cloudedhooks: disagree type=<T> classlist=<k> hooks=<k>`. Only the cloudedborn mark uses it; the live
scan, census and Atlas keep the class lists. Page-in kinds (`CbArchObj` REC, `CbPonds` ENG, `CbEnsureObjects` ENSURE) come from it:
`Platform` objects the born load made are now architecture, not kept spawns. Gap D risks: fishing spawners (ObjectSpawner, lifted
when quiet), fireplaces (H2 lifted + H4), `PostBoxJobBoard` (Mailbox RP + H9) are covered; `BandInstrument` subclasses pin.
New pins vs the class lists (fail closed, review from the disagree lines): `BandInstrument`, `FishHere`, `Phone`, `Umbrella`,
`Gift`, `WeatherStone`, `SculptingStation`, `MagicGnome*`, `Meteor`, `Potion`, `TraitChip`, `TimeMachine` and other listed classes.

### 41.3 Kept spawn count (gapbc SV 0x090800218A79BDF0, round trip 27/26)
`CbState` subtracted a kept spawn only while lot queries returned it; the check ran before `CbSettleKept` moved the WeatherStone,
the round trip after. Now `CloudedCore.CountNow` also leaves out kept spawns alive on the lot that queries no longer return.

### 41.4 Left (handoff `docs/handoff/gaps-e-classifier-1205.md`)
Native pairing (b): gate the rel32 calls at `0xACE1F5`, `0x8351AA` (`0xB22B00`), `0xB6E4F2`/`0xB6E518`/`0xB6E52E` (`0xB6D8F0`),
`0xB587D4`/`0xB587F9`/`0xB58826` (`0xB57F20`) for born lots, re-call `0xB22B00(0)`, `0xB6E4F0`, `0xB587D0` after the page-in layer
load; then drop `sCbArch` / `CbDropArchTwins` / re-key and the Mark op 5 pre-count of Stairs/Pool/Platform. `DropByRecord` (selftested)
is the fallback (a). The WHOLE rule for H3 target interfaces is [inferred] (§36.5.2).

### 41.6 Gapbc BP fixes (2026-12-05)
- 5 lots read `differs` with one replayed `WorldBuilderData` data object still on the lot when the §30 wait hit 2x the check cap
  (gone by the round trip, 9/9 equal). The wait now runs to `kWbdMaxPasses` (10x the cap); at that ceiling the check logs
  `cloudedborn: wbd-pending lot=... left=N` instead of `differs` (the final `pagein` line still says `census=differs`).
- The required `mark blockers ... | sole blocker:` line is split by the 470-char diag cap on BP (gap B), so the tail sits on a
  `ts3fixes: + ` piece; the gape queue regex accepts either line.
- Lot `0xF590003344965830` 120/119 with census equal and no class diff: count-only, not explained statically; `CountNow` (§41.3)
  covers it only if the extra object is a kept spawn off the query. Watch it in the gape run.

### 41.7 Gape2: native helper creators deferred on born lots (pairing method b, built, not run)
`[Clouded] Born` (no new switch; Born is default off) now also rewrites 9 `call rel32` sites [verified, capstone 1.67, V-660-23]:
`0xACE1F5` (`Lot_LoadObjectLayer`) and `0x8351AA` (`0x835110` routing rebuild) to the stairs manager `0xB22B00`; `0xB6E4F2`,
`0xB6E518`, `0xB6E52E` to the pool manager `0xB6D8F0`; `0xB587D4`, `0xB587F9`, `0xB58826` and `0xACF0EA` (active-lot change) to the
platform manager `0xB57F20`. Contract: thiscall, ecx = manager, lot = `[mgr+0x18]` (stairs) or `[mgr]` (pool, platform), 1 / 1 / 2
stack args, no caller reads eax. The gate skips the call (`ret 4` / `ret 8`) when the lot id (`+0x48/+0x4C`) is in the born set and is
not the lot being paged in, and records the class in the row's `defer` bits; otherwise it tail-jumps to the creator (RouteSnap's
`0xB57F20` detour stays). After the page-in's layer load and scene add, inside the lot CS, the page-in calls `0xB22B00(0)` on
`lot+0x2B4`, `0xB6E4F0` on `lot+0x2BC` and `0xB587D0` on `lot+0x2C0` (each only when its call was skipped; also after a failed load,
which then makes fresh helpers as vanilla would). Each record finds its layer copy by its stored id (`0xC6DE30` / `0xB201A0` for
stairs; the room-to-id vector at `mgr+8` for pool and platform) and creates nothing; vanilla's delete list (`0xB1EC90`/`0xB1E2B0`) then
removes the IP delete-listed copies (I-660-29). Log: `clouded: born pagein-native ... defer=0x<bits>` (1 stairs, 2 pool, 4 platform,
0x100 late calls ran); `CloudedNative.Expect(id, 4)` returns the bits, top bit = gates written. Not deferred: `LotPond` (ENG,
`0xB66910`, kept as before). The positional pairing (`CbDropArchTwins`) stays as the fallback: with the gates on it finds no
pre-existing helper (arch=0) and drops nothing; the IP lot `0x08F3005343EB3F30` `unpaired Pool@L-1x3` (gapbc) is the case the
deferral removes. Native selftest + build OK (one `unseenfbc-test.h:503` timing assert flaked under a running game job, rerun clean).

### 41.8 New H3 pins reviewed (static, docs/51 V-660-24)
The world-start statics of the classes gape pinned by default were read [verified unless marked]. **WF** (global alarms, statics, the
active household, empty or shutdown-only; a later-loaded object needs nothing): `BakeSaleTable`, `BandInstrument`,
`ConsignmentRegister`, `PotionShopConsignmentRegister`, `FishHere`, `Gift` (Debug-only entry), `MagicGnome*`, `Meteor`,
`MountedFish`, `ShellWithDoor`, `Phone`, `SeasonalGnome`, `TimeMachine`, `Umbrella`, `WeatherStone` (static only; the stone is a kept
spawn), `UberBoxPedestal` (its `AdoptObjects` is the `IArtPedestal` replay below). **Still PIN:** `Urnstone` (grave claim across lots,
households), `Potion` / `SculptingStation` / `SlidingBookcase` / `TraitChip` (need a per-lot replay: `CheckVfxState`, the
`StartUpInits` body, `FogIfUnexplored`, destroy owner-less chips; not built), `TreasureChestEP10` (listener timing [inferred]),
`Wildflower` (winter ends loaded flowers' lifespan; a later page-in keeps them). **H3 targets (task 3):** `ITreasureSpawnableObject`
WHOLE holds only because `TreasureSpawnPoint` pins its lot (the static prunes treasure at spawn points); `IHasFootprintOnWorldLot` WF
(world-lot objects only); `IPartOfCookingProcess`, `IDataDrivenObject`, `IArtPedestal` are RP, now replayed per lot in
`CbWorldStartReplay` (recipe check, invalid-data destroy, `AddInteractionsToDisplayedObject`) and lifted. I-660-28 closed.

### 41.9 World-builder data left on paged lots (gapbc IP, 15 lots +1, lot 3F30 +7)
Under play flow 16 native page-ins ran back to back, then their replays; each replay destroyed only data objects whose `LotCurrent`
was its lot and skipped the data-keyed readers (`others` 15..2). EA's `StartupComplete` destroys every data object in the world
[verified]; destroy is deferred to the script tick. The ones left settle on a lot later (lot 3F30: `others=7` at its replay, 7 at the
round trip) [inferred, I-660-33]. Fix: once every queued page-in has been replayed, `CbRunChecks` destroys every data object left
in the world (`cloudedborn: wbd-sweep destroyed=N`), as vanilla has none after world start. Open (not built): the skipped
data-keyed readers (`DonatableComponent`, `TreasureComponent`, `TombObjectData`) are a correctness gap under play flow; fix = run
their per-object loaders for the lot's objects only (I-660-34).

### 41.10 Offline: expected born lots per world (tools/clouded-world-scan.ts, hook classifier port)
The scan now reads the classifier's tables from `CloudedCore.cs` and reports `hooks:` beside the class lists plus `DISAGREE` lines
(`--disagree-out`). New game, kCloudedVacant on, born yes (class lists = gape2 hooks): Sunset Valley 22, China 16, Egypt 10, France
26, Twinbrook 18, Bridgeport 11, Appaloosa Plains 17, Starlight Shores 13, Moonlight Falls 22, Sims University 12; Isla Paradiso 38
class lists vs 32 hooks (6 lots with `TreasureChestEP10`). Before gape2 (gape's H3 table) lots that flipped to not born held `Phone` (44, overlapping),
`BandInstrument` 7, `UberBoxPedestal` 2, `PostBoxJobBoard` 2. Remaining offline disagreements: `TreasureChestEP10` (6 IP lots),
`SculptingStation`, `SlidingBookcase` (no born change). Queue `clouded-all-gape2-1205` (copy of gape; requires the deferral OK line).

### 41.11 Gape3: data-keyed readers, data-object adopt + scoped sweep, pairing log, threads, replays (built, not run)
Build `native.clouded-gape3-1205` (gape2 source, rebuilt) + `ts3fixes.clouded-gape3-1205` (`--on kCloudedBorn,kCloudedVacant`);
queue `clouded-all-gape3-1205` (SV/BP/IP collect-all, dry-run clean, not armed). No new switch (all under `cloudedborn`, off).
- **Data-keyed readers (I-660-34 closed):** the replay skipped `DonatableComponent` / `TreasureComponent` / `TombObjectData`
  whenever another lot's data object was in the world (`others` > 0, nearly every play-flow page-in). What that skipped [verified]:
  Donatable `mValidTypes` / `mSelectedType` / `mDefinitions` + its `Fixup`; Treasure `RegularTreasureInfoKey` /
  `OneTimeTreasureInfoKey` / `AdventureKey`; Tomb trigger links (+ `TombObjectDynamicComponent` on linked objects), TNS texts,
  cause-effect FX flag, adventure key, NPC-activatable triggers. Fix (`CbReadKeyed`): EA's key enumeration (every data object in
  the world, `GetAllAttributes` / `GetAllRoots` as EA builds them), then EA's own per-object loader (reflection) only for keys whose
  object is on the paged lot, in EA's order. Donatable / Treasure read through the object's own lot data object as in EA, so other
  lots' data objects cannot change the result; no object of another lot is read twice. Log `data-keyed readers ran: objects=N others=M`.
- **Unsettled data objects (I-660-33):** a data object that stands on the lot but has `LotCurrent` null / world lot at the replay is
  adopted by `LotManager.GetLotAtPoint` (EA's `Get` would otherwise find no data for the lot, so `LoadWorldBuilderData` read
  nothing); the read window's lot cache is pre-filled with it, it gets the StartupBegin steps and the destroy. An adopted
  wrong-instance object is not replaced (EA's replacement needs `LotCurrent`): logged `old-instance=N`. Log `wbd-adopted=N`.
- **Sweep scope (task 5):** live games create no data object (`WorldBuilderData` mode is None after `StartupComplete`; Write only
  under the edit-in-game switch; the only other creator is the StartupBegin replacement) [verified]. The sweep now destroys only data
  objects first seen while a page-in waits for its replay (outside edit town); ones already in the world when a page-in starts with
  none pending (e.g. a library lot's, which vanilla keeps) are `foreign` and never touched. It only queries `WorldBuilderDataObject`,
  so no other object can be destroyed; vanilla destroys every world-file data object at world start, household lots included, so a
  data object from a born lot's layer is one vanilla never has. Log `wbd-sweep destroyed=N kept-foreign=K`.
- **Pairing log:** `cloudedborn: pairing lot=0x... path=defer|position|none defer=0x<bits>` (defer = gates written, no pre-existing
  helper; position = `CbDropArchTwins` fallback). The gape3 queue requires `path=defer`. **LotPond** needs no deferral: the engine
  makes the pond helper from the terrain pond outside the object layer at the same load step in vanilla and born games (§16), so it
  is vanilla's own object with vanilla's id and has no layer twin; a second copy reads `differs`. Fallback is exact for it.
- **Threads (task 2) [verified, static agent]:** all 9 gated sites run on the sim thread (callers: `Lot_FinishLoad` / `Lot_Load`,
  `0x835110` from routing-rebuild / houseboat / bulldoze / save ICs, lot import, `ServiceList_SimUpdate` slot `+0x20` for
  `0xB58826`, `IC_World_SetActiveLotImpl` / user-tool IC for `0xACF0EA`); build-tool vtable wrappers `0xB6E500` / `0xB587E0`
  [inferred sim]. Same thread as the page-in, so no lock is needed; no caller reads eax; `0x835110` does not read stair records
  after the call; the wrappers' `mgr+0x1C` counter is decremented before the call (skip keeps it right); `0xB58800` clears
  `mgr+0x28` even when skipped (the late full pass covers it) [inferred]. After a failed load the `defer` bits stay, so a retry
  re-runs the creators; they are idempotent (records adopt by id; vanilla calls them repeatedly) [inferred].
- **Replays (task 4):** `Potion` (lab slot 0 potion `StopVisualFX`), `SculptingStation` (slot 0/1 sculpture added-to-station),
  `SlidingBookcase` (`FogIfUnexplored`, before the world-builder data step as in EA) replayed per lot and lifted [verified].
  Still PIN [verified]: `TraitChip` (EA destroys owner-less chips by world-start owner state; page-in can only read it now),
  `TreasureChestEP10` (a household switch while the lot is out resets loaded chests only), `Wildflower` (winter while out does not
  end the flowers' lifespan). Exact rules would need world-start owner ids and household-switch / winter event times recorded by the
  StartupComplete hook (next step). Offline scan: IP 38 class lists vs 32 hooks; only `TreasureChestEP10Land/Water` disagree (3 lots
  each); the queue forbids every other `cloudedhooks: disagree`.
- **Lever 1 cherry-pick (5f5b878bc):** `Lot.PostWorldLoad` gives a non-residential lot without a venue sub type its type from an
  object count; born it counts 0 (`MiscellaneousExpectingPeople`, never recounted). Picked: such lots stay loaded at the mark
  (`UntaggedVenue`, CloudedCore api 11), a recount after page-in for lists from older builds, `marked-venue ... sub=` log, scan rule
  `untagged venue type`. Lever 1's §43 text stays on its branch.
## 42. Sim-blocked unload (all paths): the de-sim stub (2026-12-05, static, built, not run)

Rodney 2026-12-05: NPC homes cloud; non-household Sims on the lot or heading to it are de-instantiated, far-Sims replace this
later; a seen Sim does not make the lot wait (cancel, walk off screen, de-instantiate). Widened the same day: one module for
**every** unload path (born clouding, re-cloud, street cloud docs/372, Atlas layered tile page-out and paging).

**Module** `mods/ts3fixes/src/UnloadDesim.cs` (game side) + `UnloadDesimCore.cs` (pure rules, selftest `tools/selftest/unloaddesim`).
Switch `kCloudedDesimStub` (shortcut `unloaddesim`, default **off**, needs `kCloudedBorn`). API, swappable for far-Sim hand-off:
`ClearArea(lot, reason, clouded, out refs)` -> true = the area unloads now (walks in flight do not hold it), false = keep it loaded;
`BeforeEnter(lot, why, who)` = destination rule, synchronous page-in before EA's body. Street cloud and Atlas call the same two later.

| Per Sim (`UnloadDesimCore.Classify`) | Action |
|---|---|
| household, selected, null description, unknown scope (`IsPlayerSim`: no active household = household) | keep the area loaded, never touched |
| non-household, on the area, unseen (`TownieUnseen`) | cancel queue (EA `CancelAllInteractions`), EA fade-and-destroy |
| non-household, on the area or heading to it before the unload, seen | cancel, EA Go Here to `Service.GetPositionInRandomLot(lot)`, destroy once unseen; 2 s real-time ceiling or failed walk -> EA fade-and-destroy (never a pop) |
| heading to an area that is already out | page the area in (`pagein-for ... why=heading`) |
| resident away, not heading | ignored (its `LotHome` alone loads nothing; going home pages in) |

Hooks: mark (`CbMark`) sets `LotFacts.DesimClear = yes` with the switch, so `Decide` / `AllReasons` skip the four NPC-home rules
(a Sim is on the lot, a Sim refers to the lot, residential, a household lives here; `UnloadDesimCore.Lifts`); household rules 3-5
stay live. Live scan (`CbScan`): a born lot whose first refusal is one of the four goes through `UdLive` -> `ClearArea`. Destination
pre-hooks: `SimDescription.Instantiate(Lot, ResourceKey)`, `SimDescription.InstantiateOffScreen(Lot, ResourceKey)`, `Sim.MakeSimGoHome`
(7-argument overload the shorter two call). Walk-offs polled each frame (`UdTick` in `CbStep`), cleared at world load / quit.
Logs: `clouded-desim: lot=0x.. sims=N walkoff=M refs=<reason>`, `clouded-desim: pagein-for sim=.. lot=.. why=..`,
`clouded-desim: walkoff sim=.. lot=.. ms=.. result=..`, guard `clouded-desim: household-touched` (must never print).
Harness op `CloudedBornCheck desimhome`: a de-instantiated resident is made for its still-born home (destination page-in), then sent home.

### 42.1 Gap table (static)

| # | Reference from a Sim / description into the lot | Status | Evidence / handling |
|---|---|---|---|
| D1 | EA's own de-instantiate path keeps `SimDescription` + household | [verified] | `GameObject.FadeOut(false, true)` sets opacity 0 and adds a persisted global alarm **one sim-minute** later that calls `Destroy` (`kGlobalObjectFadeTime`); `Sim.Destroy` -> `Dispose` clears `SimDescription.CreatedSim`, disposes the queue, removes the autonomy actor, notifies situations (`NotifyParticipantDeleted`), `RemoveSimFromAllServices`, releases vehicle references, `Occupation.OnDispose`. Stub: EA's `SetObjectToReset` then `FadeOut(false, true)` (EA `DaycareSituation.ForceRemovePerson` pattern); **the area stays loaded until the touched Sim is destroyed** (fade entries tracked in `sUdWalks`, `ClearArea` answers `desim in flight N`) |
| D2 | Ownership, family inventory, bed/seat assignments, relationships to objects | **closed** [verified] | Relationships, money, career, `LotHome`, family inventory, pregnancy live on `SimDescription` / `Household` (pregnancy re-binds in `Sim.OnCreation`); `PreferredSeat` is a sit context, not ownership. **Broke, fixed:** `BedData.Owner` holds the Sim instance and nothing clears it on destroy (the bed part stays owned by a dead Sim) -> EA `Bed.RelinquishOwnership(s, household)` on the home lot's beds before the fade (also unhooks `HouseholdSimsChanged`); the page-out drops a dangling owner anyway. **Broke, fixed:** the Sim inventory is destroyed (`Inventory.Dispose`) -> D13 |
| D3 | Home-lot routing (go home) | handled | `MakeSimGoHome` pre-hook pages the home in first; route-to-lot via queued targets: live scan rule 10 pages in (1 s) |
| D4 | Instantiation for a lot (visitors, invites, pick-ups, story-progression arrivals) | **closed** [verified] | every `SimDescription.Instantiate` overload ends in `Instantiate(Vector3, ResourceKey, bool, bool)`; EA `SendSimHome` places an un-instantiated resident at `lotHome.EntryPoint()` (on the home lot; callers: gangway, `RoleManagerTask`, special merchant, story-progression add Sim / pet / horse / servo / roommate, move-ins, merges, offspring). Hooked: `PosHook` pages in `LotManager.GetLotAtPoint(position)` before EA's body (`pagein-for ... why=instantiate at`); the `Lot` overloads keep their hooks (their point is off the lot, `GetPositionInRandomLot`). [inferred] `Service.CreateNpcSim(pos)` positions: covered by the same base hook |
| D5 | Story-progression move-ins | handled before (Lot.MoveIn, SelectRandomLotForNPCMoveIn pre-hooks) | |
| D6 | Service / role Sims bound to the lot | unchanged | services serve household lots only (§12.1); role givers and situations keep `kScriptRefers` (not lifted); a Sim with `AssignedRole` on the area now keeps it loaded (D7) |
| D7 | Pets, horses, babies, toddlers, carried, ghosts, plumbots, statues | **closed** [verified] | `Terrain.GoHere` serves pets and horses (horse branches), `MakeSimGoHome` has no species check; plumbots / servos are `Sim`s on the same path; `Destroy` returns a ghost to its grave. Differences handled: **babies and toddlers** cannot take Go Here off a world lot -> EA fade directly (as EA `SendSimHome`); **carried Sims, Sims in a vehicle or on a horse** (`Parent` set), **carriers / ridden horses** (a Sim parented to them: destroying the carrier destroys the slotted child, possibly household), **role Sims, sculpture Sims** (`Sim.SculptingTemporarySimDescriptionIDs`), **genies, imaginary friends** -> never touched, keep the area loaded (`UdOdd`). [inferred] a household passenger in an NPC's car: covered (`Parent` on the passenger is the vehicle, the driver too) |
| D8 | Off-screen point | [verified] | `Service.GetPositionInRandomLot(lot)`: footpath/sidewalk off screen near the lot entry, 30 m then 200 m |
| D9 | Repeated scans re-trigger a walk-off | handled | one entry per Sim (`sUdWalks`, walks and fades) |
| D10 | Re-cloud (`RecloudDecide`, `feature/recloud-1204`, R4) | **closed** (branch `gaps/f2-recloud-desim-1205`) | `RcFacts` sets `DesimClear` only with `unloaddesim` and a complete household reference walk that does not reach the lot; `RecloudDecide` then skips the four NPC-home rules (R4 occupied among them); non-household Sims on / living at / with a queued target on the lot no longer count as open interactions (exit slot / posture container still refuse); `RecloudOut` calls `ClearArea(lot, "recloud", false)` and holds the page-out (`desim in flight`) until the Sims are gone. Selftest: D10 cases + mutation (lift without `DesimClear`) in `tools/selftest/cloudedcensus`. Build `ts3fixes.recloud-rc1j-1204`, queue `recloud-rc1j-1204` |
| D11 | Street cloud (docs/372) and Atlas tiles | **closed** (pointer) | docs/372 §7 note on `feature/street-cloud-1204`: street cells call `ClearArea` / `BeforeEnter`, no own de-sim code. Atlas tile page-out / paging: same two calls when Atlas wires its unload (Atlas repo not touched here) |
| D12 | A household Sim in a household window (multi-window) | [inferred] covered by `IsPlayerSim` (selectable) | |
| D13 | Instance-held state lost at destroy | **closed** [verified] | Lost and re-derived on the next `Instantiate`: buffs (removed in `Dispose`), current outfit (back in the default outfit; `AgingState.PreInstantiateSim` may age the Sim on the way), motives, queued interactions, carried objects (destroyed with the slots) [motives / carried: inferred]. Invisible: the stub only touches unseen Sims or Sims that walked out of view, the same as EA's own townie departure (`GoToVirtualHome` fade). **Fixed (was a real loss):** the inventory: EA re-grants only starter objects, so the items move to the household's family inventory (EA `Inventory.MoveObjectsTo` precedent) and come back on the next instantiation (`UdRestore` in the base hook), each replacing a fresh EA grant of the same type; after a world quit the stash is gone and the items stay in the family inventory (kept, not lost). Accepted: buffs / outfit / motives of an NPC reset as after an EA departure (no save data, not visible) |
| R8 | Hooks on yielding methods; cancel + Go Here pushed from our task, not the Sim's thread | **closed** [verified] | yielding hooks (`Instantiate`, `MakeSimGoHome` reach `Simulator::Sleep`) are stub-remapped (swap-stack audit, `SavedStacks.cs`). EA pushes onto other Sims from a task: `RoleManagerTask` -> `SendSimHome` -> `MakeSimGoHome` -> `InteractionQueue.Add`; `CancelAllInteractions` is asynchronous (the head interaction only gets an exit reason); `FadeOut(false, true)` only adds an alarm (EA `DaycareSituation.ForceRemovePerson`, `MovingSituation.ReachedOffscreen` call it from callbacks). Same pattern, no change |

Build `ts3fixes.clouded-gapf-1205` (`--on kCloudedBorn,kCloudedVacant,kCloudedDesimStub`). Queue `clouded-desim-gapf-1205` (BP + IP,
soft steps; marks above gapbc BP 9 / IP 24; round trip equal; `household-touched` forbidden; `desimhome` gohome check), dry-run clean,
**NOT ARMED** (Rodney: no test until this gap list is closed: D2, D4, D7, D10, D11, D13).

## 43. Lever 1: cloud venues, community and rabbit-hole lots (2026-12-05, static + offline scan, switch only, not built)

Goal (Rodney): cloud lots as necessary, including the venues refused today as "purchasable venue type" (BP 17, IP 16, §26) and
the rabbit-hole and role-giver pins. Static read of the script decompile (Sims3GameplaySystems / Sims3GameplayObjects; the pack
code is merged into these). Line numbers are the decompile's; method names only.

### 43.1 Holder table (summary; per-row evidence in the handoff `docs/handoff/lever1-venues-1205.md`)

| group | holder | reads the lot's objects? | treatment |
|---|---|---|---|
| lot picks | `Lot.HowMuchItWantsSimToCome`, `IsOpenVenue`/`GetHoursOfOperation`, `LotManager.GetCommercialLots`/`GetAllCommunityLots`, hot spots, active-career picks (firefighter, stylist, lifeguard, performer), `Service.IsServiceRequested` | no, the Lot record [verified] | KEEP |
| visit / go-to | `VisitCommunityLot.Run` (front door, `IResortTower`, shell, after-arrival autonomy), `GoToCommunityLot.Run`, `GoToLot.Run`, `VisitLot.Run`, phone invitations | `VisitCommunityLot`/`VisitLot` yes [verified] | PAGE-IN-ON-DEST (hook H1/H2 below) |
| NPC venue filler | `FakeMetaAutonomy.FindAssignment` (rabbit-hole interactions on every community lot), `FakeMetaAutonomySituation` ctor (`GetObjects<RabbitHole>`) | yes [verified] | PAGE-IN at `Service.CreateSituation` (H5) |
| service Sims | `ServiceSituation.DoRouteToLot` (may teleport onto the lot) | no [verified] | PAGE-IN at H6 |
| venue type | `Lot.PostWorldLoad` -> `UpdateCommercialMetaAutonomyType`: on an **untagged** lot (undefined sub type) the venue type comes from an object count (park, gym, bookshelf, graveyard, pool, beach, fishing, rabbit hole) | yes [verified] | PIN untagged lots (born: counts 0 -> wrong type, never recomputed by us) |
| role givers | `RoleManagerTask.FillRoleGiverObjects` (`Queries.GetObjects<IRoleGiver>()`, fill pass every >= 120 sim-min, plus forced passes; corrected §52.5 [verified]), roles drop when the giver is gone | yes [verified] | PIN in role hours (a page-in on arrival brings staff up to 30 sim-min late for a household visitor) |
| rabbit holes | `RabbitHole.OnLoad` -> `CareerLocation.OnLoadFixup` fills `Career.Locations`; `Career.OnLoadFixup` binds the saved rabbit-hole id, else first location / none; `CareerManager.FixUpCareersAndCareerLocations` repairs and reassigns school | yes, at world start [verified] | PIN (a household Sim's job / school would move: household rule) until a per-object must-load stub exists natively |
| rabbit-hole lookups | `GetRabbitHolesOfType` / `GetClosest...` / `GetRandom...`, `Occupation.SpawnRandomJobHelper`, combo parts | yes [verified] | PIN with the rabbit hole |
| Showtime gig | `Gig.PrepareVenueForShow` (`IShowFloor`, `ICrowdMonster`) | yes [verified] | PIN while a gig is scheduled, or page in at the alarm (H10) |
| resorts | `ResortManager` hourly / wedding / feeding checks | yes [inferred] | PIN |
| spawns on lot picks | wildflowers, scavenger, unicorn pool, meteor, time portal, protest | spawn [inferred] | page in on pick (existing §27 rule) |
| prices / buy venue | `RealEstateModel.GetPropertiesForSale`, venue map tag, `PurchaseVenue` test | worth from contents [verified call sites] | PAGE-IN when the UI opens (H9, like `MovingDialog.Show`) |
| nightly cleanup | `LotManager.CleanUpLotsAndInventories` | yes; a born lot has nothing to clean [inferred equal] | KEEP |

Destination page-in hook points [verified signatures]: H1 `InteractionInstance.RunInteractionWithoutCleanup()` (every
interaction run; target is a born `Lot` or sits on one), H2 `InteractionQueue.Add` / `AddNext` (x2) / `PushAsContinuation`
(early start), H3 `Lot.PlanToLotEx` / `PlanToLot` / `RoutingComponent.RouteToLot(ulong)` (backstop only: `VisitCommunityLot`
reads objects before routing), H5 `Service.CreateSituation(Lot, Sim, int, ObjectGuid)`, H6 `ServiceSituation.DoRouteToLot`,
H7 `Situation.ForceSituationSpecificInteraction` (3 overloads), H8 `Sim.InternalOnSetLotCurrent` (arrival / teleport
backstop), H9 `RealEstateModel.GetPropertiesForSale`, H10 `Gig.PrepareVenueForShow`. None virtual except H8.

### 43.2 What the lever can lift exactly today

Rule 14 (purchasable venue type) for **tagged** venue types (not undefined, not `kEP10_Resort`), with H1/H2/H5/H6/H7/H9/H10
page-in first. Rabbit holes, role givers, untagged community lots, resorts and gig lots stay pinned (reasons above). Offline
scan (`tools/clouded-world-scan.ts`, new columns `would_born_venues`, `reason_venues`; installed worlds, new game):

| world | born today | lever on | gained lots (objects) |
|---|---|---|---|
| Isla Paradiso | 38 | 49 | +11 (1923) |
| Appaloosa Plains | 17 | 25 | +8 (1916) |
| Moonlight Falls | 22 | 30 | +8 (1649) |
| Bridgeport | 11 | 16 | +5 (638) |
| Sims University | 12 | 16 | +4 (424) |
| Starlight Shores | 13 | 16 | +3 (573) |
| Sunset Valley, Twinbrook, China, Egypt, France | 22, 18, 16, 10, 26 | same | 0 (record v32: no venue sub type offline; `venue?` 13/13/15/3/5 decided only in game) |
| future worlds, university test | 0 | 0 | 0 |

Community lots still pinned with the lever on (all worlds): role giver 19 (alone 12), `ObjectSpawner` 7, `BikeRack` 6 (+3 with
others), urnstone 5, `StereoCommunity` 4 (+5), `BuffetTable` 3, `Vehicle` 2, `HorseJump` 1. Rabbit-hole lots stay out of the count.

### 43.3 Gaps (open)

- G1 untagged venue type: fixed in the mark, §43.4.
- G2 role givers: a must-load stub (giver object only) or a role-hours pin needs native per-object skip; not built.
- G3 rabbit holes: same per-object stub; careers bind at world start, so a page-in cannot repair them [verified].
- G4 not checked: every enqueue passes H2; bistro / dance club / university / future venue managers; Sims3StoreObjects;
  saved roles with an absent giver; `EnsureAllLotObjects` has no C# caller [inferred].
- Proposed ledger rows (docs/51, ids at merge): A2/E1 untagged venue type from object count; D2 careers need the rabbit hole at
  world start.

Built: switch `kCloudedVenues` (default False, `Instantiator.cs` + `build-fixes.ts` tuning XML), scan columns. Not built:
`CloudedVenues.cs`, hooks, build, queue (handoff).

### 43.4 Untagged venue type: the mark pinned too little (2026-12-05, static + fix; own commit, cherry-pick for `gaps/e-classifier-1205`)

Cause [verified, decompile]: `Lot.PostWorldLoad` reads the lot's sub type from the world file, then calls
`CalculateMetaAutonomyTypeAndConsiderAddingToPublicMetaObjects`; for a non-residential lot whose sub type is
`kCommercialUndefined`, `UpdateCommercialMetaAutonomyType` sets the venue type (`GetMetaAutonomyType`) from object counts (graveyard
objects, gym objects, bookshelves, art, pools, beach objects, fishing spots, park objects, school / police / business / criminal /
science / military rabbit holes). A born lot has 0 objects at that point, so it reads `MiscellaneousExpectingPeople` (vanilla could
be `SmallPark`, `BigPark`, `Library`, ...). The other callers are Edit Town exit, the active lot's build/buy exit and an options
change, so nothing recounts it after a page-in. The type feeds venue picks (`HowMuchItWantsSimToCome`, public meta objects, active
topics), household autonomy included. Exposure [inferred]: the mark's `IsPurchasableType` test answers no for
`kCommercialUndefined`, so untagged lots passed; SV's 3 born community lots (`0x090800218A79BDF0` with `ChessTableOutdoorPark`,
`0xF57B0023FE0B9190`, `0x0908001F397A8970`; mark log `clouded-all-gapbc-1205`, rerun logs `clouded-p2-rerun*`) are record-v32 lots
with no sub type in the file; the logs never printed their in-game sub type, so whether they were untagged is not proven.

Fix (CloudedCore api 11): fact `UntaggedVenue` = `LotType != Residential && CommercialLotSubType == kCommercialUndefined` (EA's
own condition), rule `kUntaggedVenue` ("untagged venue type (counted from objects at world load)") after rule 14: such lots stay
must-load. Unknown = refuse as for every fact. A skip list written by an older build can still birth one for one load: `CbFinish`
then recounts the type after the page-in (`CalculateMetaAutonomyTypeAndConsiderAddingToPublicMetaObjects`, the public meta add is
idempotent; diag `cloudedborn: untagged recount lot=... type ...`). New diag `cloudedborn: marked-venue lot=... sub=... type=...`
for every non-residential lot the mark births (the next run names the SV lots' sub types). Offline scan: rule mirrored
(`untagged venue type`); 13 lots on newer records now report it, born totals unchanged (they had pins too). Self-test: fact table,
source shape, mutant "untagged venue not refused" (7/7 killed). Expected in game: SV born 17 -> 14 if all 3 are untagged.

## 50. No-owner pin families: Vehicle, BikeRack, Crib, BuildableShell (2026-12-05, static, built, not run)

Master holder matrix (`docs/data/clouded-holders-matrix-1205.md`, before this section): after every lever, `Vehicle` held 169 lots,
`BikeRack` 74, `Crib` 40, `BuildableShell` 28, all without an owner. Source: decompiled Steam 1.67 script DLLs (not committed).

| family | why it pins today | what EA does with it while the lot is clouded | fix | status |
|---|---|---|---|---|
| `Vehicle` (all subclasses: `CarOwnable`, `Bicycle`, `Motorcycle`, `Scooter`, `MagicBroom`, boats) | H3: `Vehicle.PostWorldLoadFixup` walks every vehicle once at world start [verified]: occupants' household map tags, `OnStartupFogSnow` (EP8), hover effect of a vehicle in use (EP11) | Not created; its parking space / rack is not either. Read from other lots only through a Sim: `Sim.GetOwnedAndUsableVehicle` (parked vehicles on `LotHome`: `ParkingSpace`, `BikeRack`, `BroomStand`; preferred vehicle by guid), `SocialTest.TestHasNewCar` / `TestHasExpensiveNewCar` / `TestBoastAboutCar` / `TestBoastAboutBicycle` (`actor.LotHome`), `Vehicle.IsOwnershipMeaningful` (`a.LotHome`) [verified]. `GetPreferredVehicle()` comparisons with a loaded vehicle answer as vanilla (the preferred one is never the loaded target when its lot is out). Headlights: `OnStartup` sets them from the clock [verified] | RP: `CbOwnablesReplay` replays the static on the lot's vehicles at page-in (EA's body, same order). A vehicle that is read from another lot keeps its lot (`CloudedCore.OwnableHold`): **resident vehicle** (a household lives on the lot: its Sims read `LotHome` from away), **owned elsewhere** (`GetOwnerLot()` is another lot), **preferred vehicle** (some Sim's preferred or reserved vehicle) | built, switch `kCloudedOwnables` |
| `BikeRack` | H3: `BikeRack.PostWorldLoadFixup` sets each slot's reserved bike from the contained bicycle [verified] | Not created; read from away only via `LotHome` (above) | RP replay (`step = "BikeRack"`); the bikes are vehicles, so a resident's rack lot stays held by the vehicle rule | built, same switch |
| `Crib` | H3: `Crib.PostWorldLoad` clears a gone stuffed-animal guid or re-parents the stuffed animal (no fade) [verified] | Not created; every reader is on the crib's own lot (`PutChildInCrib`, `InteractionQueue`, `GetObjects<ICrib>(LotCurrent)`) [verified, grep]. NPC babies live on the lot (occupied home: de-sim stub rules) | RP replay (`step = "Crib"`) | built, same switch |
| `BuildableShell` (apartments, EP6 clubs, EP9 library / union, EP11 shells) | H7 by name (no world-start static of its own; `ShellWithDoor.PostLoadFixup` is WF) | `Lot.BuildableShells` (cached `GetObjects<BuildableShell>()` per lot) is read world-wide: `DreamsAndPromisesDelegateFunctions` and `ChallengeDelegateFunctions` walk every lot's shells for household wishes, `MapTagsModel`, `Camera` (all lots), `LotManager` active-lot switch [verified, grep]. A born lot answers an empty array: a household wish would differ | **no exact rule here**: keep the shell (and its door children) loaded = native per-object keep (`gaps/rh-roleskip-1205`, planned); rule 15 (apartment) holds Bridgeport's lots anyway | pin stays, owner reassigned |

**Why the resident rule, not a page-in on demand.** A pre-hook on the readers could page the home in, but page-in is synchronous
only for the native load: script init (`ScriptProxy.PostLoad`, `OnStartup`) runs in the next simulate pass (§14.3, §14.4b), so
the reader's own call still sees no `ParkingSpace` / car [verified §14]. A home page-in when a resident becomes live (de-sim
`Instantiate` pre-hook) would precede the first read by at least a pass [inferred, timing not traced]. Not built: it pages every
NPC home whose residents go anywhere. Exact owner: native per-object keep of the vehicles plus their holders (`ParkingSpace`,
`BikeRack`, `BroomStand`), so every reader sees the real objects.

**Built** (`kCloudedOwnables`, default **off**, needs `kCloudedBorn`; household lots are never marked: rules 3-5 stay live and no
Sim is touched): `CloudedCore` H3 `Vehicle` / `BikeRack` / `Crib` now RP, lifted by `PinLifted` only with `OwnablesLift` (set by
`CbMark`); `OwnableHold` per lot; `CldVehPicksFill` (all households' preferred vehicles, live Sims' reserved vehicles); hook cache
context includes the switch; `CbOwnablesReplay` in `CloudedReplay.cs` (runs on every page-in; lots marked without the switch hold
none). Self-test `tools/selftest/cloudedcensus`: 8 new checks, mutants "ownables lifted without the switch", "resident vehicle
released", "ownables pin again" (10/10 killed; the stale "unknown H3 default" anchor fixed). Offline scan `--ownables`.

**Lots freed** (offline, `clouded-world-scan.ts --houseboats --world-types --ownables`, all levers incl. de-sim stub): born with
all levers 330 -> **368 (+38)**: Moonlight Falls +9, China +4, Isla Paradiso +4, Sunset Valley +4, Sims University +3, Starlight
Shores +3, Twinbrook +3, Appaloosa Plains +2, France +2, GPE8_Future +2, Bridgeport +1, Egypt +1, Oasis Landing 0, SWE7 0. Families
after the lever: `BikeRack` 74 -> 0, `Crib` 40 -> 0, `Vehicle` 169 -> 0 as a class pin, of which **155 lots (116 sole) stay held as
"resident vehicle"** (owner: native per-object keep), `BuildableShell` 28 unchanged. [inferred] offline: owner-elsewhere and
preferred vehicles need a live game (the world file's vehicles are taken as owned by their own lot).

**Found on the way** [verified, read]: `IceCreamTruck` picks a parking space on its destination community lot
(`mDestinationLot.GetObjects<ParkingSpace>()`); the truck is no Sim, so no destination page-in covers a born venue lot there (the
§27 `ParkingSpace` lift). Open, owner §43 venues.

Ledger candidates (not reserved, merger assigns I-660 ids): parked vehicles of a world file have no occupants (the map-tag part of
the replay is then a no-op); a resident page-in at instantiation precedes the first vehicle read.

Build `ts3fixes.clouded-veh-1205` (`--on kCloudedBorn,kCloudedVacant,kCloudedOwnables`), queue `clouded-veh-1205` (SV + BP,
collect-all), dry-run clean, **NOT ARMED**.
## 46. Per-object keep: rabbit-hole and role-giver lots born with their kept objects (2026-12-05, static, built, not run)

Goal (Rodney): load and unload all lots. Lever 1 (§43) left rabbit-hole lots (careers bind at world start) and role-giver lots
(staff up to 30 sim-min late) pinned. Switch `kCloudedKeepObjects` (ts3fixes, default False) + `[Clouded] KeepObjects=1`
(ts3native.ini, default 0); needs `kCloudedBorn`. Branch `gaps/rh-roleskip-1205` (gap E + gap F merged).

### 46.1 Static answers

| # | claim | status |
|---|---|---|
| N1 | The only call of `ObjectService_CreateFromStream 0x939B60` is at `0xC71067` inside 0xC70320's record loop (thiscall, ECX = service, 11 stack args, `ret 0x2C`, returns the object or 0); args 3/4 = the record's object id, the only fact known before the create | [verified, capstone 1.67] |
| N2 | A record has no length prefix: it cannot be stepped over, the create always runs (no load-time gain, fewer live objects only) | [verified] |
| N3 | EA's placeholder path: `or [obj+0x28], 0x400000` (0x93A184) + Script component (0x741D50) byte +0x22 = 1 (0x93A18B); the tail at 0xC71206 sends flagged objects to `DestroyById 0x939420` instead of the layer add (+0x30 = 0xACDFC0); names / fix-up / scene add run later over the layer list | [verified; layer list = +0x14/+0x18 inferred from docs/274] |
| N4 | A live id makes 0x939B60 return before reading the record (stream out of step); id (0,0) draws a fresh id and reads the record in full | [verified 0x9399F0] |
| N5 | The pending script-binding drains 0x94EF80 / 0x94FB60 skip ids that are gone (FindById 0x939560) | [verified] |
| M1 | Rabbit-hole lookups (`GetRabbitHolesOfType` / closest / random) read only `GetObjects<RabbitHole>()` + the proxy position; careers bind in `RabbitHole.OnLoad` -> `CareerLocation.OnLoadFixup` -> `Career.OnLoadFixup` | [verified] |
| M2 | Door jigs (`RabbitHoleDoorJig`) are made by `RabbitHole.OnLoad`; a jig loaded from a world file destroys itself; combo parts (15 classes) are made out of the world by `AddComboPiece` | [verified; "no lot" inferred] |
| M3 | Going to work routes to the proxy's enter slots through the lot's routing world; leaving routes outside on the lot | [verified call; path effect inferred] |
| M4 | `FillRoleGiverObjects` (every >= 120 sim-min: the 30-min sleeps run only the active-role update; `RoleManager.sForceSimulate` from `VelvetRopes` / `Bartending` forces a pass early; corrected §52.5) uses `GetObjects<IRoleGiver>()`; `Role.StartRole` needs the giver in the world | [verified] |
| M5 | Givers that read other lot objects: Piano (band instruments), BarAdvanced / BarProfessional (extenders, counters, surfaces), ShowStage (show floor, lights), VelvetRopes (other ropes), PoolBar (world-start fixup); registers, barista bar, kissing booth, concessions tend only the giver | [verified; the last group inferred] |
| M6 | `SeasonalLotMarker` is a community-lot world-start reader outside both kinds | [verified] |
| M7 | `FillRoleGiverObjects` skips givers on non-community lots (§48, I-660-B02) | [verified, holder hunt EP-B] |

### 46.2 Built

- Native (`clouded.cpp`): mark op 6 writes `k <lot> <object>` rows (the lot's cloud ids; old readers skip them), row flag 16
  (`CL_KEEPS`). Born load of a keep row: EA's layer load runs with the gate on; every record whose id is on the cloud list is
  flagged as EA flags a placeholder, so EA's own tail destroys it. Records on no list (combo parts, world-file jigs, anything the
  lot query did not return) load: fail-safe. Page-in: a record not on the cloud list is a live kept object; its record is created
  with id (0,0) and flagged (twin destroyed in the tail); `before` may hold the kept objects. Gate site patched only with
  `KeepObjects=1` (log `OK   clouded: born keep objects (...): 1 call sites`).
- Managed (`CloudedBorn.cs` `CbKeepCloud`, `CloudedCore.KeepKind` / `KeepPlan` / `KeepNeedsOthers`, api 11): a lot whose only
  pins are kept kinds (`RabbitHole` base or `IRoleGiver`, EA assemblies, not a class of M5) is born with the keep set = kept-kind
  objects closed over parent/child links (a link off the lot refuses, the whole lot kept = no keep). Log
  `cloudedborn: keep lot=0x.. objects=N clouded=a/b kept=k`; mark summary `keep-lots N`.
- Destination rule: a keep lot pages in when any Sim targets one of its objects (SimRefers, live scan) or is on it; the de-sim
  stub never clears Sims for a keep lot (mark drops the desim lift, live scan skips `UdLive` on flag 16). Household, selected and
  unknown Sims: never touched (page-in only).
- §48 input: role-giver pins (IRoleGiver, H7 role-giver classes) apply only to community lots (`ClassifyHooks(..., community)`,
  `CldHooksOf(type, community)`); a Piano on a residential lot no longer pins it.
- Census: the row's count is the vanilla count; after the page-in the lot holds kept + the rest, checked as before.

### 46.3 Offline (tools/clouded-world-scan.ts, columns `would_born_keep`, `reason_keep`, `kept_objects`; line `KEEP`)

| world | born (hooks) | keep on | gained lots | objects clouded | kept |
|---|---|---|---|---|---|
| Isla Paradiso | 32 | 40 | +8 | 458 | 38 |
| Bridgeport | 11 | 22 | +11 | 371 | 38 |
| Appaloosa Plains | 17 | 25 | +8 | 459 | 41 |
| Starlight Shores | 13 | 19 | +6 | 213 | 48 |
| Moonlight Falls | 22 | 30 | +8 | 900 | 99 |
| Sims University | 12 | 21 | +9 | 463 | 55 |
| SV, Twinbrook, China, Egypt, France, future, test | | same | 0 | | |

The scan does not apply M5 or the §48 community rule yet (upper bound for role-giver lots).

### 46.4 Gaps

| # | gap | status |
|---|---|---|
| K1 | Twin create side effects (footprint, rabbit-hole portals, events 0x27/1/7) undone only by DestroyById | [inferred], queue checks the round trip |
| K2 | NPC enter/exit routes before the page-in (SimRefers pages in when the interaction is queued; a Sim already inside at world start: none at a new game) | [inferred] |
| K3 | Re-cloud of a keep lot (gaps/f2): `CareerLoc` must keep the kept rabbit hole; re-cloud must use the same keep set | open |
| K4 | `SeasonalLotMarker`, ShowStage, gig, resort, untagged venue lots stay pinned | by design |
| K5 | If 0x936DF0 fails, EA frees its list without the tail: flagged objects stay half made (as EA placeholders) | [verified branch 0xC711AD] |
| K6 | Queue's work / school steps are optional (the new-game household may have no job) | open: forced job fixture |

Builds `native.clouded-rhskip-1205`, `ts3fixes.clouded-rhskip-1205` (`--on kCloudedBorn,kCloudedVacant,kCloudedKeepObjects,kCloudedDesimStub`).
Queue `clouded-rhskip-1205` (SV + BP, repros `clouded-rhskip-sv` / `-bp`), dry-run clean, **NOT ARMED**.
Proposed docs/51 rows (ids at merge): N1+N2 (V), N4 (V), N5 (V), M2 door jigs / combo parts (V/I), K1 (I).
### 42.2 Gap list closed (2026-12-05, static, built, not run)

All rows of §42.1 are closed or accepted with a reason (static: decompiled script DLLs; runtime coverage in soft steps). Code
changes in `UnloadDesim.cs`: EA reset before the fade; the area answers `desim in flight N` until each Sim it touched is
destroyed (EA's fade destroys one sim-minute later, so a paused game keeps the lot loaded) or has walked off the lot; residents'
inventory goes to the family inventory and back on the next instantiation; bed owners released; odd Sims (carried, carriers, riders,
vehicle, role, sculpture, genie, imaginary friend) keep the area; babies and toddlers fade without Go Here; a queued interaction that
targets the Lot itself counts as heading; base `Instantiate(Vector3, ResourceKey, bool, bool)` hooked (D4). Logs: `clouded-desim: fade
sim=.. kind=<species>/<age> stash=N`, harness ops `desimhomepos` (D4) and `desimstate` (`fades= stashed= restored= beds= walks= kinds=`).

Build `ts3fixes.clouded-gapf2-1205` (`--on kCloudedBorn,kCloudedVacant,kCloudedDesimStub`), queue `clouded-desim-gapf2-1205` (BP + IP,
gapf steps + `desimhomepos` + `desimstate` soft; `fade ... kind=` required; `household-touched` forbidden at 0: the gapf queue allowed
one line, fixed). Re-cloud port (D10): branch `gaps/f2-recloud-desim-1205` off `feature/recloud-1204`, build
`ts3fixes.recloud-rc1j-1204`, queue `recloud-rc1j-1204`. Both NOT ARMED.

Known limits [inferred, docs/51 I-660-31..33]: a non-household Sim routing near the lot without a queued target on it still refuses a
re-cloud for the moment (`PendingRoutes`, transient; ClearArea cannot see a terrain Go Here target); the inventory stash lives in
memory, so a world quit between the fade and the next instantiation leaves the items in the family inventory; a fresh EA grant is
replaced one-for-one by type only (two phones before: both come back, the fresh one is dropped).

## 52. Reader proxy: readers outside a clouded lot without its objects (2026-12-05, static, core built, live rules not built)

Goal (Rodney 2026-12-05): a clouded lot leaves only terrain; no kept objects. The readers outside the lot must get the vanilla
answer from a lot record, a non-object proxy, or a page-in that finishes before the reader. Branch `gaps/reader-proxy-1205`
(on gap E + `holders-veh`, `rh-roleskip`, `f-desim-stub`). Source: decompiled Steam 1.67 script DLLs (not committed).

### 52.1 Reader table

| family | readers outside the lot (needs; when) | record / proxy exact? | exact source chosen | status |
|---|---|---|---|---|
| rabbit holes | `Career.Locations` is filled only by `RabbitHole.OnLoad` -> `CareerLocation.OnLoadFixup` [verified]; `Career.OnLoadFixup` binds the Sim's job by owner object id, else the first location, else fails, and `CareerManager.OnLoadFixup` then drops the job (school: `AssignSchool`, same) [verified]; `GetRabbitHolesOfType` / closest / random, job lists (`ShowRandomJobs`, story-progression `GetJob`, `IsEligible`), `CareerSelectionModel`, carpool scheduling at startup (`ScheduleCarpool` dereferences the bound location) [verified]; carpool departure = work start - 1 h - travel; go-to-work push targets the rabbit hole object [verified]; destroying a rabbit hole runs `RepairLocation` (Sim moved or quits) [verified] | no: the location object must exist at world load, and a proxy is not a `RabbitHole` for the object queries | early page-in is exact only with a load-time hook: hold `CareerManager.OnLoadFixup`'s drop for jobs whose location lot is proxy-born, page the lot in before the first reader (job lists, carpool at work - 3 h, any interaction), then rerun `Career.OnLoadFixup` (rebinds by id, clears old alarms first [verified]). Re-cloud of such a lot must never run `RabbitHole.Dispose` while a Sim works there | **not built** (keep §46 stays the only working path) |
| role givers | `FillRoleGiverObjects` (object query on `IRoleGiver`, community lot, inside the window) runs every >= 120 sim-min, not 30 (§46.1 M4 corrected [verified]); `Role.CreateRole` -> `StartRole` pushes on the giver; daily start alarm needs the giver; `Role.OnLoadFixUp` removes a role whose giver is missing [verified] | no: `IRoleGiver` extends the engine object interfaces; the query returns engine objects only [inferred] | early page-in: per lot the earliest window start (`IRoleGiverExtended.GetRoleTimes`, else `RoleData.StartTime`), page in by start - lead (lead >= one page-in + one simulate pass), and before any fill pass inside the window; keep in until the last window end. A new game has no saved roles, so `OnLoadFixUp` is moot on the born load [inferred] | core rule built (`Due`), live wiring **not built** |
| resident vehicles (NPC homes) | `GetOwnedAndUsableVehicle` (returns the real vehicle; drives it), `SimRoutingComponent.SetRouteOptions` reads it on **every route** (EP8 `CarUFO`), socials `TestHasNewCar` / `TestHasExpensiveNewCar` / boasts (`mOwnerLot == actor.LotHome`), `IsOwnershipMeaningful` [verified]. Every reader is a live Sim whose `LotHome` is the lot | socials only (owner lot, `TimeOfPurchase`, `Value`); driving needs the object | early page-in at the Sim's instantiation: every `SimDescription.Instantiate` overload ends in one create, and `Sim.OnStartup` registers `SimUpdate`, so the Sim's first own route runs in a later pass [verified]; the page-in started in the pre-hook queues script init before that [inferred, order inside the pass not traced]. Page-in keeps world-file ids (preferred-vehicle guid stays valid) and loads from the stream (no `OnCreation`, `TimeOfPurchase` kept) [inferred, to check live]. Owner-elsewhere and preferred vehicles stay pinned (`OwnableHold`) | core rule built, hook **not built** |
| `BuildableShell` | penthouse wish/challenge checks (`[0].Tuning.kIsPenthouse`, `Length`), `GameplayMovingModel`, `Camera.GetClosestVisibleLot` (`Length == 0`), `Household.RemoveGreetedLotForHousehold` (min `Level`), `MapTagsModel` (shell id); routing into the lot = destination page-in [verified] | yes from a record `{count, [0] penthouse, min level}` if `GetObjects` order of `[0]` is kept [inferred]; map tag needs the id | record (mark time) + per-reader pre-hooks | **not built** |
| time statue (Oasis Landing, §47) | `CauseEffectService.BuildTimeStatues` (from `Terrain`) builds from the statue objects; `TimeStatueRecordData.GetStatueLotObjectGuid` (UI) [verified, coordinator note: its buff can reach a played Sim] | lot guid from a record `{type, lot}`; the build needs the object | page in ahead of the build pass, or replay `BuildStatue` at page-in | **not built** |
| urnstone | `FindGhostsGrave`, `SimDescription.Find`, unique-id checks, homeless descs from urns, genealogy, haunting [verified] | no: the dead Sim's `SimDescription` lives only in the urn | stays pinned | by design |
| TreasureChestEP10, TraitChip | writers (`OnHouseholdChanged` resets loaded chests; `NukeZombieTraitChips` destroys ownerless chips) [verified] | record of "reset pending" / chip owner, replayed at page-in [inferred] | replay | **not built** |
| Wildflower | `CanSpawnWildflowers` counts uncollected flowers world-wide against `kMaxWildflowersInWorld` [verified] | record of the per-lot uncollected count (+ lifespan, winter expiry) [inferred] | record + reader hook | **not built** |

Small replays designed in §47 (not built here): `TubeElevator`, `HoloGraphicPlantObject`, `StereoCommunity` (safe to run twice).

### 52.2 Built

- `CloudedReaderProxyCore` (in `CloudedCore.cs`, api 13): `Served` / `ProxyLot` (served pins: rabbit hole, role giver, resident
  vehicle, BuildableShell; owner-elsewhere / preferred vehicles, urnstones and every other pin stay), `kFlagProxy = 32`, window
  rules `MinutesUntil` / `InWindow` (over midnight) / `Due(now, start, end, lead)`.
- Native `clouded.cpp`: `CL_PROXY = 32` kept by the mark (row flag), native selftest updated.
- `tools/clouded-world-scan.ts --reader-proxy`: columns `would_born_proxy`, `reason_proxy`, line `PROXY`; venues lever assumed on.
- Self-test `tools/selftest/cloudedcensus`: 7 new checks, 4 new mutants (21/21 killed).
- No switch, no build, no queue yet: `kCloudedReaderProxy` must ship with the live rules, never with the classifier alone (a
  rabbit-hole lot born without the load-time job hold drops household careers).

### 52.3 Lots freed (offline, `--houseboats --world-types --ownables --reader-proxy`, upper bound)

Against venues lever + hook pins: **+63 lots** with zero kept objects (50 rabbit hole, 7 role giver, 3 both, 3 BuildableShell;
plus 37 venue-lever lots that need no proxy). Per world (all gains incl. venue lever): Isla Paradiso +20, Starlight Shores +20,
Moonlight Falls +18, Appaloosa Plains +16, Bridgeport +14, Sims University +11, Oasis Landing +1. SV, Twinbrook, China, Egypt,
France: 0 (venue type not in that record version). Resident-vehicle lots need the de-sim stub (occupied homes), not in this scan.

### 52.4 Ledger candidates (ids at merge)
Rabbit-hole missing at load drops the job (`CareerManager.OnLoadFixup`) [V]; `RabbitHole.Dispose` runs `RepairLocation` [V];
role fill pass >= 120 sim-min [V]; `SetRouteOptions` reads home vehicles on every route (EP8) [V]; born page-in keeps world-file
object ids and skips `OnCreation` [I]; instantiate pre-hook page-in init runs before the new Sim's first route [I].

### 52.5 Live rules built (2026-12-05, second pass; static, not run)

Switches (ts3fixes, both default off): `kCloudedReaderProxy` (needs `kCloudedBorn`; vehicles also `kCloudedOwnables` +
`kCloudedDesimStub`) and `kCloudedRabbitHoleHold` (rabbit holes; ships off pending Rodney). Code: `CloudedProxy.cs`, the mark in
`CloudedBorn.cs` `CbMark`, the scan in `CbScan`, the instantiate pre-hooks in `UnloadDesim.cs`.

- **Mark:** a lot pinned only by served pins gets a row record instead of kept objects: flag 32 + family bits (64 rabbit hole,
  128 role giver, 256 resident vehicle) + one daily role window (quarter hours in bits 10..23). Native keeps bits 6..31 as is
  (`CL_PROXY_REC`, native selftest case). A family whose rule is off or not exact keeps the pin: rabbit holes without the hold
  switch, vehicles without the de-sim stub or with a non-resident reader (owner lot elsewhere, a Sim living elsewhere prefers
  or reserves it: checked per vehicle because `OwnableHold` names a resident lot first), role givers whose windows cover the
  whole day, BuildableShell (not built). The live rules read the row, not the switches.
- **Role givers:** EA's `RoleManagerTask` loop fills, then sleeps 4 x 30 sim-min (each runs only the active-role update), so
  the fill pass runs every >= 120 sim-min [verified]; `VelvetRopes` and `Bartending` set `RoleManager.sForceSimulate` and force
  a pass at any time [verified]; the pass asks `IsValidTimeForRoleGiver` (`GetRoleTimes`, else every `RoleData` window)
  [verified]. Rule: the lot is must-load from window start - 150 sim-min to window end (a cover of every giver's windows, start
  rounded down, end rounded up + 15 min), so any pass, also a forced one, inside a window finds the giver. The fill period does
  not enter the rule. `GetRoleTimes` read at mark time equals the live value [inferred: no giver class was checked for
  state-dependent times].
- **Resident vehicles:** `CbProxyHome` runs first in all three `SimDescription.Instantiate` pre-hooks (any scope): the home
  pages in before the Sim exists. `Sim.OnStartup` registers `SimUpdate` with `Simulator.AddObject` [verified], so the Sim's own
  first route (which reads the home vehicles through `SetRouteOptions`) runs in a later simulator pass; the page-in loads the
  objects synchronously and their script init runs before or in that pass [inferred, order inside the pass not traced: the queue
  logs `why=proxy home` first]. A resident already in the world at a scan makes the home must-load (`resident instantiated`).
- **Rabbit holes (`kCloudedRabbitHoleHold`):** pre-hook on `CareerManager.OnLoadFixup` (one hook covers its three vanilla
  callers: `SimDescription` fixup, `Household` import, `Sim` startup [verified]). While a born proxy row with rabbit holes is out,
  a job or school whose `mCareerLocOwnerGuid` names no object in the world is taken out of the manager before EA's body and kept
  aside (EA would bind it to `Locations[0]` or drop it [verified]); the manager has no job until the rebind, so no reader sees a
  half-fixed career. Every rabbit-hole row is must-load from live start (job lists, pushes and map picks that read rabbit holes
  are unbounded, so no later trigger is exact). Once no rabbit-hole row is out and every page-in finished its replay, the job goes
  back and EA's `CareerManager.OnLoadFixup` reruns: `Career.OnLoadFixup` binds by owner id (the paged-in `RabbitHole.OnLoad`
  ran `CareerLocation.OnLoadFixup` [verified]), clears and sets the work alarms [verified]. Household result = vanilla: the same
  fixup on the same objects; vanilla never drops the job because the building exists there [verified, static]. Ceiling 5 min
  real: rebind anyway (EA's own no-building result) with `ceiling` in the line. Lines: `rabbit-hole hold sim=`, `rabbit-hole
  rebind jobs=N bound=N dropped=N`. Open [inferred]: `CbLive` answers during world load (the hook resets the cache), and the
  born rows are set before the first career fixup; a held Sim's celebrity state is computed without the job until the rebind.
- **Harness:** `CloudedBornCheck("careers-base")` stores every Sim's job/school/level/bound rabbit hole in the first-visit game
  (every lot loaded = the vanilla control), `"careers"` compares the born game against it.
- **Not built:** BuildableShell record + reader hooks (penthouse checks, camera, greeted lot, map tags need the shell id), time
  statue page-in / replay, TreasureChestEP10 / TraitChip / Wildflower records, `TubeElevator` / `HoloGraphicPlantObject` /
  `StereoCommunity` replays (handoff).
- **Offline rescan** (`--houseboats --world-types --ownables --reader-proxy --atlas <boundless-atlas>`, BuildableShell no longer
  served, role windows not checked offline, upper bound): +104 lots against the hook pins (venue lever + proxy): IP +20, MF +20,
  SS +19, AP +18, BP +14, SU +12, OL +1; SV, TB, China, Egypt, France 0.
- **Queue** `clouded-proxy-1205.json` (NOT ARMED, correctness, SV + BP): careers equal after the rebind (`differs 0 missing 0
  held 0`), BP proxy lots marked, rabbit-hole rebind `dropped=0`, a household Sim to work, BP art gallery (role giver, born under
  the proxy) visit, round trip equal; `scriptErrorsMax: 0`.

Ledger candidates (ids at merge): role fill pass >= 120 sim-min plus forced passes [V]; `SetRouteOptions` vehicle read happens in a
later pass than the instantiate pre-hook [I]; mark-time `GetRoleTimes` equals live [I]; `CareerManager.OnLoadFixup` has three
vanilla callers and tolerates reruns [V].

## 55. Rabbit-hole lots clouded in live mode (2026-12-05, `kCloudedRabbitHoleLive`, static, built, not run)

Goal (Rodney 2026-12-05): rabbit-hole lots stay clouded in live mode; every reader defers and attaches after the lot loads or
pages it in first; Sims keep their jobs through clouding and re-clouding and wait for a page-in only when they must get there.
Branch `gaps/rh-live-1205` (on `gaps/reader-proxy-1205`). Code: `CloudedRabbitHoleLive.cs`, `CloudedRhLiveCore.cs`, small hooks in
`CloudedProxy.cs` (mark map, scan rule, rebind). Switch `kCloudedRabbitHoleLive` (default off, needs `kCloudedRabbitHoleHold`).
Source: decompiled Steam 1.67 script DLLs (not committed), one static RE pass.

### 55.1 Choke points (by kind)

| choke point | kind | readers behind it | strategy |
|---|---|---|---|
| `Sims3.SimIFace.Queries.GetObjects(Type)` / `CountGlobalObjects(Type)` with a rabbit-hole type (`RabbitHole` or subclass, or an interface only rabbit holes add) | engine query (managed wrapper) | `RabbitHole.GetRabbitHolesOfType` / closest / random (31 call sites: shopping, books, theatre, careers, opportunities, City Hall rewards, hospital, academics, map tags, burglar) and ~51 direct `GetObjects<T>` / `CountObjects<T>` (challenges and dreams "exists" checks, map tags, real estate, meta-autonomy, phone / computer) [verified] | (b) every out rabbit-hole row pages in synchronously before the query answers |
| `Career.get_Locations` (`SharedData.Locations`, filled only by `RabbitHole.OnLoad`) | property | every job list: `ShowRandomJobs`, `ValidRabbitHoleCareers`, `FindProfessionTest`, `FindClosestCareerLocation`, `CareerSelectionModel`, story-progression `GetJob` (a career with no location is hidden) [verified] | (b) the rows that may host that career (career map, 55.2) page in first |
| `CareerManager.OnLoadFixup` | load fixup | job / school binding by `mCareerLocOwnerGuid` [verified, §52.5] | (a) hold, rebind per Sim once its own building is in |
| `CareerLocation.Dispose` (from `RabbitHole.Dispose` at re-cloud) | dispose | `RepairLocation`: rebind to another location or `LeaveJob` [verified] | (a) detach first (`RhRecloudDetach`) |
| `GetJob.SimSearchContext.IsValid` | story progression | jobless Sims get a job [verified] | (a) a held Sim is employed: not valid |
| `RabbitHole.RouteNearEntranceAndEnterRabbitHole`, `RabbitHoleInteraction<,>.Run`, `InRabbitHolePosture` | base method / generic base / posture | every visit and work shift [verified] | none needed: they need a `RabbitHole` target, which exists only when the lot is in; the target is found through the query or a camera-near / destination page-in. Sims inside keep the lot (55.4) |
| `CareerLoc.Owner` dereferences | field | 50 of 55 sites without a null check (careers 24, opportunities 10, ...); the work interaction's test reads `target.CareerLocations[career.Guid]` [verified] | a bound job's building must exist: bound household / instantiated jobs keep their rows in (55.3) |

Not found: `RabbitHoleSituation` (none), tombs are not rabbit holes, `ShowVenue` is a rabbit hole (covered). Not hooked: per-lot
`GetObjects(Type, lotId)` (SpatialCache owns that patch; a per-lot query on a clouded lot reads it empty like any clouded lot) and
the 9 direct `RouteNearEntranceAndEnterRabbitHole` callers (they need the object too). Stand-in rabbit-hole objects for (c) were not
pursued: the readers need `Owner.RabbitHoleProxy` position and id, and the engine query returns engine objects only [inferred].
Split: (a) 3, (b) 2 hooks covering ~82 reader sites + job lists, (c) 0 (the career map is a record used only to pick rows).

### 55.2 Mark: career map
A rabbit-hole row with the switch on carries flag 512 and one bit per hosted career / school guid (hash): bits 24..31, plus
10..23 when the row has no role window. A row without flag 512 hosts every career (old marks fail closed). A false hit only pages
a lot in early. Self-test: no overlap with the window or family bits.

### 55.3 Live rule (scan, `RhLiveMust`)
A rabbit-hole row is must-load while a held job / school it may host belongs to: a household, selected or unknown-scope Sim, or an
instantiated Sim (always: `CareerLoc.Owner` readers run every frame), or an unseen NPC from work start - 180 sim-min to work end
on a work day (schedule unknown, a lead over midnight, an overnight tail: due). Otherwise the row stays out. Commute: the
two-hour alarm runs at start - 2 h, go-to-work at start - average travel, carpool at start - 1 h [verified]; a household Sim's job
is bound (its row in) before any of them, so the commute waits 0. Not-instantiated Sims need no rabbit-hole object for their work
day: every work alarm checks `CreatedSim` first and there is no off-screen work path [verified]. Lateness: no separate penalty;
pay runs from `mTimeStartedWork`, `mSkippedDayOfWork` only when the Sim never arrives [verified].
Rebind (`RhTick`, switch on): per Sim once each held occupation's building resolves (or no out row may host it: EA's own
no-building result), after every page-in replay; no 5-min ceiling drop.

### 55.4 Re-cloud (for the re-cloud branch to call)
`RhRecloudRefusal(lot)`: refuse while a household / selected / unknown-scope or instantiated Sim's job or school is bound there,
or any Sim is inside one of its rabbit holes (`ActorsUsingMe`; `RabbitHole.Dispose` does not eject them, the posture would dangle
[verified dispose body, dangling inferred]), or a fact is unknown. Else `RhRecloudDetach(lot)` right before the objects go: NPC jobs
and schools bound there leave the manager (owner id written) and join the hold, so `CareerLocation.Dispose` finds no bound
career. The re-clouded row must carry `RhRecloudRowBits(lot)`. Not wired here: `RecloudDecide` lives on
`gaps/f2-recloud-desim-1205`; the integrator adds the two calls (`RcObjectsRefusal`, before dispose).

### 55.5 Lots kept clouded (offline, `clouded-world-scan --reader-proxy`, upper bound)
Rabbit-hole lots pinned only by proxy families stay out after live start unless a household job / school maps to them (new game:
typically 0-2), until the first rabbit-hole query or job list: Bridgeport 12, Twinbrook 13, Future 15, Isla Paradiso 10,
Starlight Shores 10, Appaloosa Plains 9, Moonlight Falls 9, Sims University 9, University test 4, Sunset Valley 5, Oasis Landing,
China, Egypt, France 0 (other pins); total 96 of 137. How long they stay out depends on how often live play runs a rabbit-hole
query (map tags, shopping, opportunities): the queue logs `rhlive page-in lots=N why=...` per reader [unmeasured].

### 55.6 Built, queue, open
Self-test `tools/selftest/rhlive` (core rules + hook shape, 10/10 mutants killed). Build `ts3fixes.clouded-rhlive-1205` (born +
vacant + desim + ownables + proxy + hold + rhlive ON, test only; native unchanged = `native.clouded-proxy-1205`). Queue
`clouded-rhlive-1205.json` (NOT ARMED; SV + BP; repros `clouded-rhlive-sv/bp`): control careers, rows out after live start, job
list + query page-ins, ~2 sim-days at speed, careers equal, re-cloud answer. Ledger candidates (ids at merge): job lists hide
zero-location careers [V]; work alarms need an instantiated Sim [V]; `RabbitHole.Dispose` does not eject Sims inside [V];
`CareerLocation.Dispose` skips careers not in the manager [V]; re-cloud page-in keeps rabbit-hole object ids [I].
Open: the hooks fire on the sim thread only (worker queries skip); a visit target found by `@type` / broad `GetObjects<GameObject>`
does not page in (same as any clouded lot); NRaas StoryProgression's own job finder is not guarded.

## 56. Deferred rabbit-hole queries (2026-12-05, `kCloudedRabbitHoleDeferredQuery`, static, built, not run)

Rodney 2026-12-05: "Can't we just replace it with our own deferred implementation?" §55 (b) pages in every out rabbit-hole row
the first time any reader queries a rabbit-hole type, so the gain may end at the first map tag or shopping test. Goal: a query
pages in only what its caller uses, or nothing. Code: `CloudedRhQuery.cs`, `CloudedRhQueryCore.cs` (pure), hooks in
`CloudedRabbitHoleLive.cs`; native skip-list records in `clouded.cpp`. Switch `kCloudedRabbitHoleDeferredQuery` (default off,
needs `kCloudedRabbitHoleLive`). Source: one static pass over the decompiled Steam 1.67 script DLLs (not committed).

### 56.1 Reader sites by what the caller uses [verified, static]

Correction to §55.1: 26 helper call sites (`GetRabbitHolesOfType` H3 24 + `GetClosestRabbitHoleOfType` H4 2; `GetRandomRabbitHoleOfType`
has no managed caller) and 69 direct global queries = **95 global sites** (not ~82), plus 34 per-lot queries that §55 does not hook.
`Queries.CountObjects<T>()` goes through `SimIFace.Queries.CountObjects(Type)`, not `CountGlobalObjects`: §55 missed the 18 count
sites (a count on a clouded rabbit-hole lot read low). Fixed here for both switch states (the count hook pages in with the deferred
switch off, answers from records with it on).

| class | sites | examples | deferred answer (built) |
|---|---|---|---|
| 1 count / exists | 23 | `CountObjects<ISchoolRabbitHole>` (aging), coupon checks, `GoShopping` / `GoToBookstore` / `TakeToHospital` tests, `WorldHasSchoolRabbitHole`, `TestCanBeScouted`, subway / hover-train `Length > 1` tests | 17 built: every `CountObjects` site (12 in this class) = loaded + records, no page-in (exact); 5 H3 "any?" tests (`GoShopping` ×2, `GoToBookstore`, `TakeToHospital`, `WorldHasSchoolRabbitHole`) = loaded matches, else one lot of that `RabbitHoleType` pages in. Not built (6): 3 `Length > 1` / `>= 2` tests, School graduation `Length == 0`, bar-brawl police `Length`, opportunity requirement (filters first): fail closed, type-narrowed |
| 2 type / position / lot / name | 12 | map-tag picker (`LotCurrent`), protest schedule (`[0].LotCurrent`), opportunity lot targets, real-estate list, graduation alma mater name, rewards notice (`ObjectId`) | not built: the readers keep the object (`AddTag(rh)`, `FindProperty(rh)`), a stand-in would have to be a `RabbitHole`; fail closed, type-narrowed |
| 3 pick one, use it | 53 | random by type ~25 (shopping, bookstore, theatre, police, mausoleum, rewards, field trip), closest ~10 (H4 hospital / hideout, science lab voucher, subway, hover train, **route station lookup**), first / type match ~9, type + lot 5 (job creation, opportunities), player picks in a store UI 3 | H4 (2 sites): the closest pick runs on loaded proxies + records, only the winner's lot pages in, then EA's body picks it (exact; a tie pages in). Not built: random picks (an exact uniform draw needs the caller's own list), the direct closest sites (no position reaches the engine-query hook): fail closed, type-narrowed |
| 4 iterate all, touch each | 7 | `MapTagManager.Reset` (×2: map-tag rebuild on household switch / travel / load), `EnsureLawEnforcementWorkers` (new private-eye job), Stadium `StartNewGame`, 3 without a managed caller or dev-only | every row holding that type (exact needs them); runs per map-tag rebuild, rare otherwise [inferred] |

Hot site [verified call, rate inferred]: `SimRoutingComponent.CheckAndUpdateRouteForStations` queries `IStation` on every route plan
with subway / hover-train planning on, then picks the station closest to the route start and end. Fail-closed type narrowing pages in
only the station lots (BP subway, Future hover train), not every rabbit-hole lot. A record pick there needs a hook on that method.

**Type narrowing (all classes, built):** a query the table does not answer pages in only the out rows holding a rabbit hole of the
queried type (and `RabbitHoleType` for H3 / H4): exact, since no other row adds to the result. Records unusable (old skip list, an out
row without records, an unknown type key, any throw) = every out row, as §55.

Sites still paging in (type-narrowed, records present): classes 2 + 4 = 19, class 3 without H4 = 51, class 1 not built = 6:
**76 of 95** (48 since §56.4); page-in-all of every rabbit-hole row happens only with unusable records. Per-lot queries (34) read a clouded lot empty,
as any clouded lot (§55.1, unchanged).

### 56.2 Records and object ids

The mark writes one record per rabbit hole of a proxy row into the skip list (native ops 7 / 8, `r <lot> v0..v7` lines; old readers
skip them): object id, type key (FNV-1a of the full type name), `RabbitHoleType`, proxy position (EA's closest pick reads
`RabbitHoleProxy.Position`). `CloudedNative.RhRec(i, what)` reads them back; native selftest covers the parse and the read.

Object id: stable across clouded and paged [verified by construction]: the page-in loads the lot's object stream, and the stream create
restores each object's saved id (`ObjectService_CreateFromStream 0x939B60` from `0xC70320`, `ReserveId 0x9399F0`: a non-zero id is used
when no live object holds it, docs/51 V-613-1, V-613-3). The clouded lot has no live rabbit hole, so the id is free [inferred: no
other object takes a world-file id meanwhile; `ReserveId` draws random ids for new objects]. The records key on lot id + object id;
the stand-in mapping fallback (lot + type + position) is not needed.

### 56.3 Built, queue, open

Log: first call per site `cloudedborn: rhquery: class=N site=<type.method> pagein=N`; harness op `rhqstats` (per-class calls / page-ins,
first 12 sites). Self-test `tools/selftest/rhquery` (core + hook shape, 8/8 mutants killed); native selftest `clouded-test.h` 'r' rows.
Builds `ts3fixes.clouded-rhquery-1205` (switch on) and `ts3fixes.clouded-rhquery-off-1205` (same, deferred off), native
`native.clouded-rhquery-1205` (records; needed for the on arm). Queue `clouded-rhquery-1205.json` (NOT ARMED; SV + BP, on / off arm;
repros `clouded-rhquery-sv/bp` = rhlive steps + `rhqstats` after the 2-sim-day fast-forward and at the end; careers equal, household,
`scriptErrorsMax 0` kept). The mark must be fresh (the repro's game 1 marks): an old skip list has no records and fails closed.
Results for every caller equal vanilla (exact answers or a page-in before the vanilla body runs), so no scope rule is needed.
Ledger candidates (ids at merge): count path is `CountObjects(Type)` [V]; 95 global + 34 per-lot sites [V]; route station lookup per
route plan [V call, rate I]; page-in keeps rabbit-hole ids [V construction, I no reuse].
Open: random picks (~25) need per-caller hooks that draw from the caller's list (`Sim.GoShopping.Run`, `GoToBookstore.Run`,
`GoToTheatre.Run`, `RewardsManager`, police / mausoleum situations); the station lookup hook; class 2 readers keep the object (no stand-in).

### 56.4 Pick-one sites, route stations, map tags, lookup cost (2026-12-05, built, not run)

**Query order [verified, static RE of Steam 1.67 TS3W.exe].** `Query_GetObjects` (`0x749630` → `0xD798F0`) walks two EASTL
`hash_map<ObjectId, …>` of the script host: A (`+0x1658`, live objects) then B (`+0x1678`, created since the last ScriptTick).
Buckets go 0..n-1 by `(uint32)id_lo % bucketCount`; a new or re-created object goes to the HEAD of its bucket chain (`0xD72BF0`);
a rehash (`0xD72170`) reverses chains. `Query_CountObjects` (`0xD74C00`) walks only A. So the order is neither id order nor
insert order, and a clouded session already differs from vanilla: fewer objects (a smaller prime bucket count), paged objects
in B until the next tick, then at the head of their chain. The §55 / §56 page-in paths therefore never kept the vanilla order.

**Pick-one sites (class `pad`, 21 caller methods, 26 query sites).** Each verified site takes a global rabbit-hole query (or a
copy of it), draws once with `RandomUtil.GetInt(0, n - 1)` (no draw when n = 1), reads only the drawn slot, and has no other RNG
draw or rabbit-hole query in between: Hideout (drill-hole convict reward), `Theatre.ForceShowAtRandomTheatre`, `GoShopping.Run`
(H3 Clothing + Grocery joined), `GoToBookstore.Run`, `GoToTheatre.Run`, alma mater name, field trip, coupon store (3 types, its own
`GetInt`), spa coupon, rewards celebration / delivery (H3 City Hall), mausoleum ×4 (grave, KillSim, KillRoommate, future
descendant), police ×3 (keg / teen party break-up, arrest), prom location, secrets text, intro tutorial ×3. The answer:
1. candidates = loaded objects + out records of the type, ordered by **mark rank**: the mark now writes one record per rabbit hole
   of the WORLD in the global query order (record index = rank; a combo piece under its combo's lot), so loaded and out candidates
   sort into the marking session's order;
2. the draw is peeked: native `CloudedNative.Rng` saves the script MT19937 (host `+0xC30`, 0x9C8 bytes, docs/125 §2.1) in place,
   ts3fixes calls the caller's own `GetInt(0, n - 1)`, pages in only the winner's lot, then restores the RNG (the page-in's own
   draws are undone too);
3. the returned array / list has the vanilla length n with the winner in every slot, so the caller's real draw (same state, same
   n) lands on the winner.
`BarBrawlSituation.CallPoliceAndJoinBrawl` (class `paddraw`) draws but never uses the result: loaded objects in their slots, nulls
for out ones, no page-in. Joined pick (`GoShopping`): the first H3 call draws over both types and hands the second call its share.

**RNG equality [verified by construction per site, order inferred].** Same draw count (n kept, the one `GetInt` per site read in
the decompiled bodies), same RNG state at the caller's draw (restored), same candidate set (loaded + records, type and
`RabbitHoleType` filters as EA's). Order equals the marking session's order. Cases where it can differ from a given vanilla
session, all [inferred]: (a) two candidates of the queried type in one hash bucket in a session whose insert history differs
from the mark's (a fresh vanilla load of the same save builds the chains in load order), or a rehash since the mark; (b) a rabbit
hole created since the mark has no rank: the site falls back to the narrowed page-in (`(pad fallback)` in the site log); (c) a
combo piece re-created at page-in with a fresh id: same fallback; (d) the autshadow reference run or a non-engine `RandomGen`:
no peek, fallback. A fallback is the §56 behaviour (rows of that type page in), never a wrong pick. The old page-in paths had
(a) for every candidate (head insert / map B), so the padded answer is closer to vanilla than paging in.

**Route station lookup (class `station`, own hook).** `SimRoutingComponent.CheckAndUpdateRouteForStations` is wrapped; while it
runs, an `IStation` query answers from loaded stations + records (records keep the station's own position). The closest station
to the route start and to the destination (first strictly closer, `Vector3.Length`, as EA): out stations that win neither end stay
out (they lose EA's loop, answer = loaded stations); an out winner pages in only when the body then builds the station route (the
same test: both found, not the same station, saving enough distance or the hover-train interaction); when the body would return,
the answer is empty and it returns at that test. A tie at a minimum with an out record falls back to the narrowed page-in. The hook
names the caller, so this hot query does no stack read.

**Map tags and the real-estate list (class 2) [verified, static].** `MapTag` keeps a `GameObject` target, subscribes to its
`ObjectDisposed` in the constructor and its subclasses read the target (`ActiveCareerMapTag` the career rabbit hole, clicks route
to `Target`); `RealEstateManager.FindProperty(rh)` keys property data by the object. With `kCloudedStableIds`
(`gaps/clouded-identity-1205`), a lazy tag would need: hooks on the base `MapTag.Target` / `ObjectGuid` / `Position` getters
(subclass overrides bypass them), a constructor path that takes a stable id instead of an object, and a reattach entry that
re-subscribes `ObjectDisposed` when the lot pages in. Every `new XMapTag(rh, …)` site still needs a real object to construct.
Left paging in (type-narrowed); a design after the identity module lands, not built here.

**Class 4 frequency [verified callers, rate inferred].** `MapTagManager.Reset` ×2: household switch, travel return, world load;
`EnsureLawEnforcementWorkers`: a new private-eye job; `Stadium.StartNewGame`: new game / world start; 3 without a managed caller or
dev-only. All rare: left as is (exact needs every row).

**Site lookup cost.** `RhqCaller` (up to 12 `StackFrame` reads) is timed: `rhqstats` prints `lookups <n>/<us>us`. It runs only on
rabbit-hole queries while rabbit-hole rows are out; the hot station query no longer uses it. Replace the rest with per-caller flags
only if the run shows it matters (more than ~1 ms per sim-minute).

**Still paging in (type-narrowed, never every row while the records are usable): 48 of 95** [counted against the §56.1 classes]:
class 2 (12) + class 4 (7) + class 3 without pads, H4 and station (24: closest sites without a position at the query, first /
type match, type + lot job creation and opportunities, store UI picks, `AcademicCareer.OnLevelUp` (types joined in a loop),
`Occupation` job creation (filter + shuffle), `OpportunityManager.GetLotTarget` (iterates the proxies' lots), hover-train `Run`
(closest + random index)) + class 1 not built (5).

Code: `CloudedRhQuery.cs` (pad, station, mark), `CloudedRhQueryCore.cs` (`OrderByRank`, `Draws`, `StationWin`,
`StationProceeds`), native `ClRngImpl` (`clouded.cpp`, IC `Rng`). Self-test `tools/selftest/rhquery` 16/16 mutants. Builds rebuilt
under the same names (`ts3fixes.clouded-rhquery-1205`, `-off-1205`, `native.clouded-rhquery-1205`); the queue's on arms read back
`rhqstats on True records N lookups n/us` (per class: `pad`, `paddraw`, `station` page-ins next to `unknown` / `pick`).
Ledger candidates (ids at merge): query order A-then-B hash buckets with head insert and rehash reversal, Count walks only A [V];
the 26 pad sites draw once and read only the drawn slot [V]; mark-rank order equals the marking session's order [V construction],
equals a vanilla session's order except (a)-(c) [I]; MapTag needs a live target at construction [V].

## 62. Map tags of clouded rabbit holes: design C (2026-12-05, `kCloudedMapTags`, static, built, not run)

Rodney 2026-12-05 ~11:25 PHT: "build C now": the most mod-robust design. Mods only ever see EA's map tag types; a tag on a clouded
lot holds the target's stable id (the record, §56.2 / §58), known EA readers are served from the record, any other access to the
target pages the lot in first. Branch `gaps/maptag-c-1205` (on `gaps/rh-live-1205`). Code: `CloudedMapTag.cs`,
`CloudedMapTagCore.cs` (pure), small hooks in `CloudedRabbitHoleLive.cs`, `CloudedBorn.cs`, `CloudedRhQuery.cs`. Switch
`kCloudedMapTags` (default off; needs `kCloudedRabbitHoleDeferredQuery` for the records, so also `kCloudedRabbitHoleLive`).
Source: one static pass over the decompiled Steam 1.67 script DLLs and UI.dll (not committed).

### 62.1 Lifecycle [verified, static]
- `MapTag` (abstract, `[Persistable]`) keeps a private `GameObject mTargetObject` and `Sim mOwner`; `Target` is a virtual getter;
  `ObjectGuid` = `Target.ObjectId` (else invalid), `LotId` = the target's lot id only when the target is a `Lot`, `Position` =
  Invalid unless the target is a stellar observatory, `UsesCustomPosition` = target is an observatory.
- `MapTagManager` (one per Sim that has one; `Sim.MapTagManager`) keys `mMapTagList` by `tag.ObjectGuid`. `AddTag(MapTag)` dedupes by
  that key; `AddTagInternal` calls `OnAddedToManager`, which subscribes the target's and owner's `ObjectDisposed`; the handler
  `ObjectDestroyed` removes the tag from the owner's manager. `RemoveTag` unsubscribes. `Reset` (household switch, travel return,
  world load) = `ClearMaptags` + rebuild: Sims, home / private lots, roles, City Hall tags (H3), then `GetObjects<RabbitHole>()`
  (each with `RabbitHoleTuning.kHasMaptag` gets `AddTag(rh)` -> `rh.CreateMapTag` = `new RabbitHoleMapTag(rh, actor)`;
  `kReplaceLotMaptag` takes its lot out of the lot list), shells, then a lot tag for each community lot left.
- No EA class derives from `RabbitHoleMapTag`; 71 rabbit-hole classes override the per-type getters (icon key etc.), which read statics.
- Lot targets (`HomeLotMapTag`, `VenueMapTag`, `NeighborLotMapTag`, ...) never cloud: the `Lot` object stays when its contents are out.
  Clouded targets are objects on out lots: rabbit holes (here), shells, opportunity / career targets (household jobs keep their
  rows in, §55.3).
- Map draw (UI.dll): `MapTagController.GetMaptagPos` uses the lot box when `LotId != 0`, else the object box by `ObjectGuid`
  (`UIManager.GetMapTagInfo`), else `Position` when `UsesCustomPosition`. `MapTagWin.Update` attaches the window to the object by
  `ObjectGuid` (lot id 0) and drops the tag when `GetObjectWorldPosition` is Invalid; else to the world position. Filters read
  `FilterType`, culling `AlwaysShow` / `ShouldShowActiveSimPlumbob`, icons come from `MapTagsModel.GetRabbitHoleIconKey` /
  `GetAdditionalRabbitHoleIconKeys` (both `GameObject.GetObject<RabbitHole>(tag.ObjectGuid)`). Click: `MapTag.ClickedOn` ->
  `Target.OnPick`; camera `FocusOnRabbithole(ObjectGuid)`. The camera map-view callbacks only refresh the list.

### 62.2 Readers of a rabbit-hole tag's target
| reader | served from the record | needs the object (page-in first) |
|---|---|---|
| manager key, `HasTag` / `GetTag` / `RemoveTag` / `RefreshTag` | `ObjectGuid` = record id | |
| draw position | `LotId` 0, `UsesCustomPosition` true, `Position` = record position (the proxy position, not the box centre: the tag sits up to half the building height lower [inferred]) | |
| map window attach | `ObjectGuid` Invalid inside `MapTagWin.Update` only (attach to the position); the window's real-estate line for that rabbit hole is empty until a page-in [inferred, minor] | |
| `FilterType`, `AlwaysShow` | tuning from a prototype (uninitialized instance of the record's type, never handed out); hospital / science-lab conditions as EA's | |
| `ShouldShowActiveSimPlumbob`, `ContainsNonActiveHouseholdSims`, `SimsInside` | false / false / empty: nobody is inside an out rabbit hole (§55.4 refuses a re-cloud with Sims inside) | |
| `LotAddress` | the lot's address | |
| icons | the prototype's `RabbitHoleMapTagIconKey` / `AdditionalRabbitHoleMapTagIconKeys` | |
| `HoverText` (catalog name, per object), `Hours` (sale state), `ClickedOn`, every other `Target` read (mods, unlisted EA code, casts) | | yes: hover, click and unknown callers |

### 62.3 Mod readers (local NRaas copies and the other mod sources in game-copy, read only; 2026-12-05 grep)
Both NRaas trees hold the same 193 files that name `MapTag` (hash-equal); no other local mod source touches map tags.
| mod | what it reads or does | rabbit-hole / shell tag? | runs from | served or paged in |
|---|---|---|---|---|
| Tagger (MapTagHelper, Tagger) | `GetCurrentMapTags` over all tags; for `TagType == Venue`: `LotId`, `Owner`, `RemoveTag(ObjectGuid)`, `AddTag`; never `Target` | shell tags (EA's `ShellMapTag` is type Venue); rabbit-hole tags filtered out by type | UI events (live mode, selection, map refresh) | `TagType`, `ObjectGuid`, `Owner` served; shell tags of clouded lots do not exist yet (§62.7) |
| Tagger (TrackedSim) | `HasTag(sim.RabbitHoleCurrent)`; `PreyMapTag.Target` (a Sim) | existence check only | UI | `HasTag` keys by the object id = the record id |
| ErrorTrap (DereferenceMapTag, DerefMapTag) | dereference pass: `GetCurrentMapTags` as keys, `OnRemovedFromManager`, writes `mTargetObject = null` on a tag whose target is a destroyed object | all tags | its cleanup pass | a clouded tag holds no object, so the pass has nothing to clear on it; a reattached tag holds the live object |
| Traffic, Mover, StoryProgression, Common (DreamCatcher) | own tag types, `ResetMapTagManager` / `ActiveMapTagManager.Reset()` | Reset: all tags | tasks, UI | Reset goes through the §62.4 Reset hook (records, no page-in) |
| Traveler, Register, Career, MasterController | map-tag pickers, `MapTagController` subclass, text keys | no | UI, boot | not affected |
No mod reads `Target` of a rabbit-hole or shell tag, and none reads map tags from an interaction Test or autonomy scoring path
[verified, grep of the local copies; Simler90's decompile matches EA's call sites]. Any other or future reader of `Target` pages in
and gets the real object; it logs once: `maptag: unknown caller asm=<assembly> site=<type.method> pagein lot=<id>` (EA map-tag /
UI sites log as `maptag: needs object`).

### 62.4 Built
- Reset: a per-caller flag (`MapTagManager.Reset` hook) answers its `GetObjects<RabbitHole>()` with the loaded ones only (no page-in,
  no stack read) when every out record's type is servable (`CreateMapTag` not overridden, tuning readable from the prototype); else
  the §56 narrowed page-in as before. After Reset, each out record with `kHasMaptag` gets `new RabbitHoleMapTag(null, actor)`
  through EA's `AddTag` (dedupe by id: no duplicate). `kReplaceLotMaptag`: inside Reset after its rabbit-hole query, `AddTag(lot)`
  for that lot returns null, as EA's list removal does.
- Unknown access: `MapTag.get_Target` on a clouded tag pages the lot in (`CbPageIn`), reattaches, returns EA's field (the real
  object). A failed page-in or a worker-thread read: §62.6.
- Reattach list (`sMt`, tag -> record; the identity catalogue entry of §58.3 is not merged here: same role, own table, fold in at the
  merge): page-in by any path (swept each step) sets the target back and re-subscribes `ObjectDisposed` (EA's private handler);
  object missing or of another type = `maptag: dangling`, EA's tag removed and EA's `AddTag` remakes the lot's tags. Re-cloud:
  `RhRecloudDetach` calls `MtRelease` (unsubscribe, then record, then field null: the key stays) before the dispose; any other tag
  type with a target on the lot refuses the page-out (`MtRecloudRefusal` after `RhRecloudRefusal`). Reset drops the manager's
  stale entries first.
- Household, selected and unknown Sims: tags are display only; their values equal EA's except the position note above; household
  job buildings never cloud (§55.3), so `WorkMapTag` / `ActiveCareerMapTag` never hold a clouded target. Save: §62.5.
- Harness ops `maptagstats` (clouded / added / served / pageins / reattached / dangling / released + per-site list) and
  `maptagprobe` (an outside `Target` read of the first clouded tag: `real=True clouded=False` expected).
- Self-test `tools/selftest/maptag` (core + hook shape, 9/9 mutants killed). Build `ts3fixes.clouded-maptag-1205` (rh-live base
  switches + `kCloudedRabbitHoleDeferredQuery` + `kCloudedMapTags` ON, test only); native unchanged (`native.clouded-rhquery-1205`).
- Open: shells (`GetObjects<Shell>` in Reset) on an out lot get no tag (as any clouded object); City Hall tags (H3 in Reset) still
  page City Hall lots in; the queue (`clouded-maptag-1205.json`) is in the handoff `docs/handoff/maptag-c-1205.md`.
Ledger candidates (ids at merge): MapTag keys by `Target.ObjectId`, subscribes `ObjectDisposed` at `OnAddedToManager` [V]; map draw
positions by lot box, object box or custom position [V]; no EA subclass of `RabbitHoleMapTag` [V]; per-type rabbit-hole getters read
statics, so a prototype answers them [I, checked on Hospital, 71 overrides not each read].

### 62.5 Save [verified, static]
EA never writes a map tag through the manager: `mMapTagList` and every other tag field of `MapTagManager` are `[Persistable(false)]`.
A tag reaches a save only through its owner's `ObjectDisposed` invocation list (`OnAddedToManager` subscribes `OnOwnerDestroy`;
delegates are saved, docs/09). `MtSaveHook` on `OptionsModel.SaveGameSynchronous` (Save, Save As and the async `SaveGameTask` all
write inside it): `MtSweep()` first (lots already in reattach), then every tag still clouded leaves its owner's list for the write
and is back in a `finally` right after. So no tag with a null target is written and no mod data either; after a load EA's Reset
rebuilds every tag (vanilla saves carry the same tags only as orphans that Reset never uses). The page-all of §58.2 is not on this
branch; at the merge it runs before this hook's sweep, which then finds nothing left. Counter `saveout` in `maptagstats`; log
`maptag: save, clouded tags kept out of the write n=`.

### 62.6 Null cases closed (2026-12-05)
- Page-in fails: up to 3 page-ins in a row (`CloudedMapTagCore.RetryPageIn`). Any failed try pins the lot in for the session
  (`sMtPinned`: `MtRecloudRefusal` refuses its re-cloud; logged `maptag: lot=<id> pinned in for the session`). If all 3 fail, the
  tag stays clouded (no dangling verdict on a lot that did not come in) and reattaches when the lot comes in by the background
  fill's backoff; if the object is in the world anyway the caller gets it. Left: all 3 failing and no object = the caller sees
  `null`, which is EA's own answer for a tag whose target is gone (`ObjectDestroyed` nulls the field); counter `failed`, log
  `maptag: no object for lot=...`. A native page-in failure is the only way there [inferred: no such failure seen in the clouded
  runs so far].
- Worker thread [verified, static]: the only managed code off the sim thread is the autshadow M5 worker (autonomy scoring). EA
  reads tags outside MapTags / UI only for `SelectedSimMapTag` (VideoCamera, CarUFO), `PassportShow` (Passport) and lot tags
  (Relationship), none from a Test; no mod in §62.3 reads tags from a Test. If one ever does, `MtNeed` on the worker does no
  page-in: it aborts the worker pass (`AutShadowNative.Abort(kReasonOther)`), so its result is thrown away and the sim thread runs
  the same scoring, where the read pages in and gets the real object. Counter `worker`.
- Tag height: `MtRelease` (re-cloud page-out, object still in) records EA's own draw point (`MapTagController.GetMaptagPos`: object
  box centre, y at the box top, from `IUIManager.GetMapTagInfo`), and `Position` serves it. Born records (mark time) still carry
  the proxy position: §62.7.
- Harness ops: `maptagreset` (EA Reset on the active manager, then stats), `maptagpos-base` / `maptagpos` (EA draw points of the
  control game vs the served positions), `maptagstats` adds `retries failed worker pinned saveout`.
- Queue `tools/harness/queues/clouded-maptag-1205.json` (SV + BP, NOT ARMED, dry-run clean): control game stores careers + EA draw
  points; game 2: rows out -> `maptagreset` (pageins 0) -> map view on/off x3 (pageins 0) -> `maptagpos` (soft) -> `maptagprobe`
  (`real=True clouded=False`) -> stats (reattached >0, dangling 0, failed 0, worker 0) -> rhquery gates -> save while clouded ->
  reload -> stats (dangling 0); `scriptErrorsMax 0`, careers equal (household untouched). Re-cloud keeping the tag needs the
  re-cloud branch (gaps/f2-recloud-desim-1205): not in this queue.
- Build `ts3fixes.clouded-maptag-1205` rebuilt (same switch set); native unchanged.

### 62.7 Open (next agent)
1. Born records: the mark (`RhRecMarkAll`, native `Mark` 7/8, 8 words all used) stores the proxy position, not EA's draw point.
   Needs a native record word set (op 9: tag x, y, z; parse backward compatible) and `MtVanillaPos` at the mark; then `maptagpos`
   becomes a hard gate.
2. Shells on clouded lots (`GetObjects<Shell>` in Reset): no tag yet; same pattern (record at mark, `ShellMapTag` served by
   `LotId` / `ObjectGuid` / `TagType`, `Target` pages in). Tagger reads shell tags (`LotId`, `Owner`): `ShellMapTag.LotId` reads
   `Target.LotCurrent`, so it must be served before shells can carry clouded tags.
3. City Hall (H3 in Reset) still pages City Hall lots in at every Reset: find which object reads it needs and serve them from the
   record when exact.
4. Fold `sMt` into the §58.3 identity catalogue (`kCustom` entry `maptag`) at the identity merge.
Ledger candidates (ids at merge): map tags never saved through the manager, only as owner-event orphans [V]; no mod in the local
copies reads a rabbit-hole / shell tag's `Target` or reads tags from a Test [V, grep]; native page-in failure is the only null left [I].

### 62.8 Second step: born tag height, shells, City Hall (2026-12-05, static, built, not run)
Items 1-3 of §62.7 built on `gaps/maptag-c-1205`; build `ts3fixes.clouded-maptag-1205b` (same switch set as 1205) +
`native.clouded-maptag-1205b`; queue `clouded-maptag-1205b.json` (SV + BP, NOT ARMED, dry-run clean). The armed
`clouded-maptag-1205` queue and its build are unchanged.
- **Born tag height** [built]: native `Mark` op 9 (x, y, z bits of EA's draw point on the last record; `r` lines get v8..v11,
  v11 = 1 when set). Parse takes 9 or 13 fields; a reader that expects 8 words stops after v7, so old natives read new lists.
  Internal-call version 2 (`CL_IC_VERSION`; the export struct stays 1): managed sends op 9 only on version >= 2. `RhRecMarkAll`
  calls `MtMarkTag` per rabbit hole (EA's `GetMapTagInfo` box, the same formula as the re-cloud point); unread = no op 9 and
  the record position stands in. `RhqRecs` reads v8..v11, `MtAddPending` serves it; `maptagpos` is a hard gate in 1205b.
  Records are in the skip list beside the world (sidecar), never in a save.
- **Shells** [built]: the mark writes one record per `Shell` after every rabbit hole (rabbit-hole ranks unchanged), then a
  marker record (lot `FFFFFFFFFFFFFFFF`, key `5E11A7ED`). `RhqRecs` keeps shell records apart (`sMtShellRecs`); no marker =
  a list marked by an older build: out shells get no tag, as before (fail closed). Reset: shells on out lots that EA's
  `Shell.CreateMapTag` would tag (community lot, or not a `BuildableShell`) get EA's `ShellMapTag(null, actor)` through EA's
  `AddTag`; their lots get no lot tag after Reset's shell query (flag set in the `GetObjects(Shell)` hook), as EA's
  `list4.Remove` does. Served from the `Lot` (it stays): `LotId` (= record lot; Tagger's read), `FilterType` (public spaces,
  nightlife by the lot's venue type, real estate by `IsPurchaseableVenue`), `LotName`, `LotAddress`, `Hours`, `ShowHotSpotGlow`
  (read by `MapTagWin.Update` every refresh), and nobody inside (plumbob, household, inside list). Position / custom position
  stay EA's (Invalid / false: shells draw by the lot box). `Owner`, `TagType`, `ObjectGuid` are EA's fields or the record id.
  Re-cloud release and reattach take shell tags like rabbit-hole tags; any other tag type still refuses the page-out.
- **City Hall at Reset** [built]: Reset's H3 `GetRabbitHolesOfType(CityHall)` reads `ShowInProgress` (the firework flag) and
  `RewardAvailable(actor)` (award lists keyed by Sim description id) per hall. An out hall is answered from the records:
  Reset gets the loaded halls only (no page-in, site `maptag reset cityhall (records)`). Exact when an out hall's answers are
  false/false: a born hall is the world-file hall (flag false, lists empty) [inferred, docs/51 candidate; the queue compares
  with a page-in: `maptagch` then `maptagch-in`]. A hall paged out by a re-cloud this session may hold state: then the old
  path (its lot pages in).
- Harness ops: `maptagpos-base` also stores every shell tag of the control game; `maptagshells` (equal / differs / missing /
  clouded); `maptagch` (City Hall tags of the active manager + served-site calls); `maptagch-in` (City Hall lots paged in,
  EA Reset, compared). Log `maptag: mark shells N`. Selftest `maptag` 15/15 mutants, native `TestClouded` 13-field records.
- Household, selected and unknown Sims: display tags only; every served value equals EA's for the same lot state; City Hall
  answers are per actor but read only award lists that a born hall has empty.
- Open: re-cloud keeps the tag (needs gaps/f2-recloud-desim-1205); fold `sMt` into the §58.3 identity catalogue; shells are
  marked only when the mark has rabbit-hole proxy rows (`RhRecMarkAll` returns early otherwise: shells fail closed).
Ledger candidates (ids at merge): a born City Hall answers `ShowInProgress` false and `RewardAvailable` false [I];
`GetMapTagInfo` returns the box at mark time (after a first-visit load) [I, the queue's hard `maptagpos` measures it].
