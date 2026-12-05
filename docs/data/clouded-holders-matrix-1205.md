# Clouded holder matrix, 2026-12-05

One row per lot in `clouded-holders-matrix-1205.csv`. Offline scan (`tools/clouded-world-scan.ts`, joined by `tools/clouded-holders-matrix.ts`) over the 14 installed worlds
(Riverview is not installed). **born today** = the hook classifier mark (gap E), no lever flags. **born with all levers** = `--houseboats` (lever 2) + `--world-types` (lever 3) + venue lift
(lever 1) + the de-sim stub (gap F) lifting the occupied-home rules. Pins that no lever touches still hold. [inferred] offline: pins come from class lists and the hook table, not from a game run;
the world files list NPC households only, so every occupied lot is an NPC home; household lots of a player save stay held by rule.

## Per-world totals

| world | lots | born today | born all levers | still held | NPC homes | held by pins |
|---|---:|---:|---:|---:|---:|---:|
| AppaloosaPlains | 69 | 17 | 29 | 40 | 23 | 10 |
| Bridgeport | 82 | 11 | 17 | 65 | 31 | 34 |
| China | 54 | 21 | 40 | 14 | 13 | 4 |
| Egypt | 51 | 12 | 23 | 28 | 16 | 4 |
| France | 60 | 30 | 45 | 15 | 16 | 4 |
| GPE8_Future | 31 | 0 | 5 | 26 | 7 | 2 |
| IslaParadiso | 119 | 32 | 61 | 58 | 27 | 12 |
| Moonlight Falls | 83 | 22 | 32 | 51 | 23 | 21 |
| Oasis Landing | 65 | 0 | 2 | 63 | 21 | 30 |
| SWE7UniversityTest | 19 | 0 | 0 | 19 | 0 | 3 |
| Sims University | 56 | 12 | 16 | 40 | 20 | 27 |
| Starlight Shores | 73 | 13 | 21 | 52 | 28 | 14 |
| Sunset Valley | 92 | 22 | 42 | 50 | 38 | 12 |
| Twinbrook | 83 | 21 | 35 | 48 | 30 | 9 |
| **total** | 937 | 213 | 368 | 569 | 293 | |

Born today counts only `yes`; `venue?` (venue purchasable flag unknown) lots are not counted as born.

## Holder family ranking, today (the mark names only the first failing rule per lot, so occupied homes hide their pins; a lot counts once per family it carries; "sole holder" = the only family on that lot, so lifting it frees the lot)

| # | holder family | hook | lots held | sole holder | owner | per world |
|--:|---|---|--:|--:|---|---|
| 1 | occupied NPC home (Sim on lot / LotHome / occupied) | - | 293 | 293 | de-sim stub (gap F, docs/370 §42) | Sunset Valley 38, Bridgeport 31, Twinbrook 30, Starlight Shores 28, IslaParadiso 27, AppaloosaPlains 23, Moonlight Falls 23, Oasis Landing 21, Sims University 20, Egypt 16, France 16, China 13, GPE8_Future 7 |
| 2 | rabbit hole | H7 | 82 | 69 | native per-object skip (planned) | Sunset Valley 14, Twinbrook 14, Starlight Shores 10, IslaParadiso 9, Bridgeport 9, AppaloosaPlains 9, Moonlight Falls 9, Sims University 8 |
| 3 | purchasable venue type (rule 14) | - | 82 | 82 | lever 1 (venues, §43) | Bridgeport 17, IslaParadiso 16, Moonlight Falls 11, Twinbrook 10, AppaloosaPlains 8, Starlight Shores 8, Sims University 5, Egypt 4, France 3 |
| 4 | future world (rule 12) | H8 | 68 | 68 | lever 3b (Oasis Landing, §45) | Oasis Landing 44, GPE8_Future 24 |
| 5 | tomb room / apartment shell (rule 15) | H8 | 29 | 29 | **NO OWNER**  | Egypt 11, China 7, France 5, Bridgeport 5, Starlight Shores 1 |
| 6 | empty lot (nothing to cloud) | - | 24 | 24 | not a holder (nothing to load or unload) | AppaloosaPlains 6, IslaParadiso 4, Bridgeport 4, Starlight Shores 4, Moonlight Falls 3, Sunset Valley 1, SWE7UniversityTest 1, Egypt 1 |
| 7 | venue purchasable flag unknown | - | 19 | 19 | lever 1 (venues, §43) once the type is classed | China 10, Twinbrook 2, AppaloosaPlains 2, Moonlight Falls 2, Sims University 2, France 1 |
| 8 | role giver (IRoleGiver) | H7 | 19 | 10 | native per-object skip (planned) | Starlight Shores 8, France 4, Sims University 4, Twinbrook 2, Moonlight Falls 1 |
| 9 | pin class BikeRack | H3 | 18 | 6 | **NO OWNER**  | Sunset Valley 4, Sims University 4, SWE7UniversityTest 3, Moonlight Falls 3, IslaParadiso 1, Bridgeport 1, AppaloosaPlains 1, Starlight Shores 1 |
| 10 | untagged venue type (kCommercialUndefined) | - | 18 | 18 | **NO OWNER** (lever 1 §43.4 leaves it: EA counts objects) | Moonlight Falls 6, SWE7UniversityTest 4, Bridgeport 4, Starlight Shores 2, China 1, Sims University 1 |
| 11 | gangway (dock) | H7 | 18 | 8 | lever 2 (houseboats, §44) | IslaParadiso 18 |
| 12 | vehicle | H7 | 14 | 11 | **NO OWNER**  | Moonlight Falls 5, Sims University 3, Twinbrook 2, Starlight Shores 2, IslaParadiso 1, AppaloosaPlains 1 |
| 13 | venue type not decoded in this record version | - | 13 | 13 | lever 1 (venues, §43) once the type is read | Sunset Valley 13 |
| 14 | object list not decoded (tool gap) | - | 11 | 11 | **NO OWNER** (scan tool gap) | SWE7UniversityTest 11 |
| 15 | houseboat hull | H7 | 10 | 0 | lever 2 (houseboats, §44) | IslaParadiso 10 |
| 16 | ObjectSpawner | H6 | 8 | 8 | **NO OWNER**  | Egypt 6, China 2 |
| 17 | pin class StereoCommunity | H3 | 7 | 3 | **NO OWNER**  | Sims University 5, IslaParadiso 2 |
| 18 | urnstone (IUrnstone) | H7 | 6 | 3 | native per-object skip (planned) | Twinbrook 3, Sunset Valley 1, Bridgeport 1, AppaloosaPlains 1 |
| 19 | class TreasureChestEP10 | ? | 6 | 6 | **NO OWNER**  | IslaParadiso 6 |
| 20 | pin class Crib | H3 | 4 | 4 | **NO OWNER**  | Sunset Valley 2, France 1, AppaloosaPlains 1 |
| 21 | houseboat lot | H7 | 4 | 4 | lever 2 (houseboats, §44) | IslaParadiso 4 |
| 22 | pin class HorseJump | H3 | 2 | 0 | **NO OWNER**  | AppaloosaPlains 2 |
| 23 | pin class BuffetTable | H3 | 2 | 0 | **NO OWNER**  | AppaloosaPlains 1, Sims University 1 |
| 24 | pin class BuildableShell | H3 | 2 | 0 | **NO OWNER**  | Starlight Shores 1, Sims University 1 |
| 25 | lot type not decoded (tool gap) | - | 1 | 1 | **NO OWNER** (scan tool gap) | Egypt 1 |
| 26 | pin class Piano | H3 | 1 | 1 | **NO OWNER**  | Bridgeport 1 |
| 27 | pin class PublicRoomMarker | H3 | 1 | 0 | **NO OWNER**  | Sims University 1 |

## Holder family ranking, after all levers (what is still held; the target list)

| # | holder family | hook | lots held | sole holder | owner | per world |
|--:|---|---|--:|--:|---|---|
| 1 | vehicle | H7 | 169 | 79 | **NO OWNER**  | Starlight Shores 25, Moonlight Falls 25, Sims University 23, Twinbrook 22, Oasis Landing 20, AppaloosaPlains 18, Sunset Valley 17, IslaParadiso 10, Bridgeport 8, Egypt 1 |
| 2 | rabbit hole | H7 | 100 | 69 | native per-object skip (planned) | Twinbrook 15, Sunset Valley 14, Bridgeport 12, Starlight Shores 11, Moonlight Falls 11, IslaParadiso 10, AppaloosaPlains 10, Oasis Landing 8, Sims University 8, Egypt 1 |
| 3 | tomb room / apartment shell (rule 15) | H8 | 91 | 41 | **NO OWNER**  | Bridgeport 59, Egypt 16, France 8, China 7, Starlight Shores 1 |
| 4 | pin class BikeRack | H3 | 77 | 10 | **NO OWNER**  | Sims University 21, Moonlight Falls 18, Oasis Landing 15, Starlight Shores 8, Sunset Valley 5, SWE7UniversityTest 3, Twinbrook 2, AppaloosaPlains 2, Egypt 1, IslaParadiso 1, Bridgeport 1 |
| 5 | role giver (IRoleGiver) | H7 | 48 | 12 | native per-object skip (planned) | Oasis Landing 19, Starlight Shores 9, Bridgeport 7, Sims University 5, France 4, Twinbrook 2, IslaParadiso 1, Moonlight Falls 1 |
| 6 | pin class Crib | H3 | 40 | 21 | **NO OWNER**  | Sunset Valley 7, Twinbrook 5, Moonlight Falls 5, China 4, IslaParadiso 3, Bridgeport 3, AppaloosaPlains 3, GPE8_Future 2, Egypt 2, France 2, Oasis Landing 2, Starlight Shores 2 |
| 7 | untagged venue type (kCommercialUndefined) | - | 39 | 39 | **NO OWNER** (lever 1 §43.4 leaves it: EA counts objects) | GPE8_Future 17, Moonlight Falls 6, SWE7UniversityTest 4, Oasis Landing 4, Bridgeport 4, Starlight Shores 2, China 1, Sims University 1 |
| 8 | urnstone (IUrnstone) | H7 | 30 | 9 | native per-object skip (planned) | Twinbrook 8, AppaloosaPlains 6, Moonlight Falls 4, Sunset Valley 3, IslaParadiso 3, Bridgeport 2, Egypt 1, France 1, Oasis Landing 1, Starlight Shores 1 |
| 9 | pin class BuildableShell | H3 | 28 | 2 | **NO OWNER**  | Bridgeport 21, Oasis Landing 4, Sims University 2, Starlight Shores 1 |
| 10 | cause-effect spawner (future worlds) | H6 | 26 | 8 | **NO OWNER**  | Oasis Landing 26 |
| 11 | empty lot (nothing to cloud) | - | 25 | 25 | not a holder (nothing to load or unload) | AppaloosaPlains 6, IslaParadiso 4, Bridgeport 4, Starlight Shores 4, Moonlight Falls 4, Sunset Valley 1, SWE7UniversityTest 1, Egypt 1 |
| 12 | pin class PublicRoomMarker | H3 | 25 | 0 | **NO OWNER**  | Bridgeport 24, Sims University 1 |
| 13 | pin class ElevatorInterior | H3 | 24 | 0 | **NO OWNER**  | Bridgeport 24 |
| 14 | future world residential: descendant home pick | H8 | 18 | 18 | lever 3b (Oasis Landing, §45) | Oasis Landing 11, GPE8_Future 7 |
| 15 | pin class StereoCommunity | H3 | 15 | 4 | **NO OWNER**  | Sims University 7, Oasis Landing 4, IslaParadiso 2, Bridgeport 2 |
| 16 | pin class HoloGraphicPlantObject | H3 | 14 | 1 | **NO OWNER**  | Oasis Landing 14 |
| 17 | venue type not decoded in this record version | - | 13 | 13 | lever 1 (venues, §43) once the type is read | Sunset Valley 13 |
| 18 | gangway (dock) | H7 | 12 | 8 | lever 2 (houseboats, §44) | IslaParadiso 12 |
| 19 | pin class Piano | H3 | 12 | 2 | **NO OWNER**  | Bridgeport 12 |
| 20 | object list not decoded (tool gap) | - | 11 | 11 | **NO OWNER** (scan tool gap) | SWE7UniversityTest 11 |
| 21 | ObjectSpawner | H6 | 11 | 10 | **NO OWNER**  | Egypt 9, China 2 |
| 22 | pin class TubeElevator | H3 | 10 | 0 | **NO OWNER**  | Oasis Landing 10 |
| 23 | pin class BuffetTable | H3 | 8 | 2 | **NO OWNER**  | Starlight Shores 4, Sunset Valley 1, France 1, AppaloosaPlains 1, Sims University 1 |
| 24 | class TreasureChestEP10 | ? | 6 | 6 | **NO OWNER**  | IslaParadiso 6 |
| 25 | houseboat unit partner (dock/boat count cap) | H7 | 6 | 6 | lever 2 (houseboats, §44) | IslaParadiso 6 |
| 26 | pin class HorseJump | H3 | 6 | 0 | **NO OWNER**  | AppaloosaPlains 6 |
| 27 | class KeystonePanel | ? | 4 | 0 | **NO OWNER**  | Egypt 3, France 1 |
| 28 | houseboat hull | H7 | 4 | 0 | lever 2 (houseboats, §44) | IslaParadiso 4 |
| 29 | purchasable venue type (rule 14) | - | 3 | 3 | lever 1 (venues, §43) | IslaParadiso 3 |
| 30 | class TreasureSpawnPoint | ? | 2 | 0 | **NO OWNER**  | Egypt 2 |
| 31 | class SculptingStation | ? | 2 | 2 | **NO OWNER**  | Twinbrook 2 |
| 32 | class SlidingBookcase | ? | 2 | 0 | **NO OWNER**  | Moonlight Falls 2 |
| 33 | lot type not decoded (tool gap) | - | 1 | 1 | **NO OWNER** (scan tool gap) | Egypt 1 |
| 34 | time portal | H8 | 1 | 0 | **NO OWNER**  | Oasis Landing 1 |
| 35 | time statue (future worlds) | H8 | 1 | 0 | **NO OWNER**  | Oasis Landing 1 |
| 36 | pin class ClothingPedestal | H3 | 1 | 0 | **NO OWNER**  | Oasis Landing 1 |
| 37 | class MinorPetBirdLarge | ? | 1 | 0 | **NO OWNER**  | AppaloosaPlains 1 |

## Families with no owner yet (after all levers)

- **vehicle** (H7): 169 lots, 79 sole
- **tomb room / apartment shell (rule 15)** (H8): 91 lots, 41 sole
- **pin class BikeRack** (H3): 77 lots, 10 sole
- **pin class Crib** (H3): 40 lots, 21 sole
- **untagged venue type (kCommercialUndefined)** (-): 39 lots, 39 sole (lever 1 §43.4 leaves it: EA counts objects)
- **pin class BuildableShell** (H3): 28 lots, 2 sole
- **cause-effect spawner (future worlds)** (H6): 26 lots, 8 sole
- **pin class PublicRoomMarker** (H3): 25 lots, 0 sole
- **pin class ElevatorInterior** (H3): 24 lots, 0 sole
- **pin class StereoCommunity** (H3): 15 lots, 4 sole
- **pin class HoloGraphicPlantObject** (H3): 14 lots, 1 sole
- **pin class Piano** (H3): 12 lots, 2 sole
- **object list not decoded (tool gap)** (-): 11 lots, 11 sole (scan tool gap)
- **ObjectSpawner** (H6): 11 lots, 10 sole
- **pin class TubeElevator** (H3): 10 lots, 0 sole
- **pin class BuffetTable** (H3): 8 lots, 2 sole
- **class TreasureChestEP10** (?): 6 lots, 6 sole
- **pin class HorseJump** (H3): 6 lots, 0 sole
- **class KeystonePanel** (?): 4 lots, 0 sole
- **class TreasureSpawnPoint** (?): 2 lots, 0 sole
- **class SculptingStation** (?): 2 lots, 2 sole
- **class SlidingBookcase** (?): 2 lots, 0 sole
- **lot type not decoded (tool gap)** (-): 1 lots, 1 sole (scan tool gap)
- **time portal** (H8): 1 lots, 0 sole
- **time statue (future worlds)** (H8): 1 lots, 0 sole
- **pin class ClothingPedestal** (H3): 1 lots, 0 sole
- **class MinorPetBirdLarge** (?): 1 lots, 0 sole

## Planned owners (not built)

- rabbit hole: 100 lots, 69 sole, native per-object skip (planned)
- urnstone (IUrnstone): 30 lots, 9 sole, native per-object skip (planned)
- role giver (IRoleGiver): 48 lots, 12 sole, native per-object skip (planned)

## Rules and caveats

- Household lots of a player save are never cloudable by rule; the world files cannot show them, so they are absent here.
- Hook ids are mapped from the pin names (H7 = rabbit hole / role giver / urnstone / vehicle / houseboat, H6 = spawner, H8 = future-world and tomb markers, H3 = replay-list pin classes) [inferred].
- Lever 2 unit rule is offline: a dock and its houseboat lot are born only whole; pairs are capped by count, not decoded (scan tool shortcut).
- The merge of lever 2 / lever 3 branches was too conflicted in code; only their scan-tool changes were ported (3-way) into this branch. Venue columns come from lever 1, the stub counts from gap F.
