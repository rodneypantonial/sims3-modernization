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
| China | 54 | 16 | 25 | 29 | 13 | 4 |
| Egypt | 51 | 10 | 20 | 31 | 16 | 4 |
| France | 60 | 26 | 38 | 22 | 15 | 4 |
| GPE8_Future | 31 | 0 | 5 | 26 | 7 | 2 |
| IslaParadiso | 119 | 32 | 61 | 58 | 27 | 12 |
| Moonlight Falls | 83 | 22 | 32 | 51 | 23 | 21 |
| Oasis Landing | 65 | 0 | 2 | 63 | 21 | 30 |
| SWE7UniversityTest | 19 | 0 | 0 | 19 | 0 | 0 |
| Sims University | 56 | 12 | 16 | 40 | 20 | 27 |
| Starlight Shores | 73 | 13 | 21 | 52 | 28 | 14 |
| Sunset Valley | 92 | 22 | 42 | 50 | 38 | 12 |
| Twinbrook | 83 | 18 | 22 | 61 | 30 | 9 |
| **total** | 937 | 199 | 330 | 607 | 292 | |

Born today counts only `yes`; `venue?` (venue purchasable flag unknown) lots are not counted as born.

## Holder family ranking, today (the mark names only the first failing rule per lot, so occupied homes hide their pins; a lot counts once per family it carries; "sole holder" = the only family on that lot, so lifting it frees the lot)

| # | holder family | hook | lots held | sole holder | owner | per world |
|--:|---|---|--:|--:|---|---|
| 1 | occupied NPC home (Sim on lot / LotHome / occupied) | - | 292 | 292 | de-sim stub (gap F, docs/370 §42) | Sunset Valley 38, Bridgeport 31, Twinbrook 30, Starlight Shores 28, IslaParadiso 27, AppaloosaPlains 23, Moonlight Falls 23, Oasis Landing 21, Sims University 20, Egypt 16, France 15, China 13, GPE8_Future 7 |
| 2 | rabbit hole | H7 | 85 | 69 | native per-object skip (planned) | Twinbrook 15, Sunset Valley 14, Starlight Shores 10, IslaParadiso 9, Bridgeport 9, AppaloosaPlains 9, Moonlight Falls 9, Sims University 8, China 1, Egypt 1 |
| 3 | purchasable venue type (rule 14) | - | 64 | 64 | lever 1 (venues, §43) | Bridgeport 17, IslaParadiso 16, Moonlight Falls 10, AppaloosaPlains 8, Starlight Shores 8, Sims University 5 |
| 4 | venue type not decoded in this record version | - | 49 | 49 | lever 1 (venues, §43) once the type is read | China 15, Sunset Valley 13, Twinbrook 13, France 5, Egypt 3 |
| 5 | future world (rule 12) | H8 | 46 | 46 | lever 3b (Oasis Landing, §45) | Oasis Landing 44, GPE8_Future 2 |
| 6 | lot type not decoded (tool gap) | - | 34 | 34 | **NO OWNER** (scan tool gap) | GPE8_Future 22, SWE7UniversityTest 8, France 2, Egypt 1, Moonlight Falls 1 |
| 7 | tomb room / apartment shell (rule 15) | H8 | 31 | 31 | **NO OWNER**  | Egypt 11, China 7, France 7, Bridgeport 5, Starlight Shores 1 |
| 8 | empty lot (nothing to cloud) | - | 23 | 23 | not a holder (nothing to load or unload) | AppaloosaPlains 6, IslaParadiso 4, Bridgeport 4, Starlight Shores 4, Moonlight Falls 3, Sunset Valley 1, Egypt 1 |
| 9 | role giver (IRoleGiver) | H7 | 19 | 10 | native per-object skip (planned) | Starlight Shores 8, France 4, Sims University 4, Twinbrook 2, Moonlight Falls 1 |
| 10 | gangway (dock) | H7 | 18 | 8 | lever 2 (houseboats, §44) | IslaParadiso 18 |
| 11 | pin class BikeRack | H3 | 15 | 3 | **NO OWNER**  | Sunset Valley 4, Sims University 4, Moonlight Falls 3, IslaParadiso 1, Bridgeport 1, AppaloosaPlains 1, Starlight Shores 1 |
| 12 | vehicle | H7 | 14 | 11 | **NO OWNER**  | Moonlight Falls 5, Sims University 3, Twinbrook 2, Starlight Shores 2, IslaParadiso 1, AppaloosaPlains 1 |
| 13 | untagged venue type (kCommercialUndefined) | - | 13 | 13 | **NO OWNER** (lever 1 §43.4 leaves it: EA counts objects) | Moonlight Falls 6, Bridgeport 4, Starlight Shores 2, Sims University 1 |
| 14 | object list not decoded (tool gap) | - | 11 | 11 | **NO OWNER** (scan tool gap) | SWE7UniversityTest 11 |
| 15 | ObjectSpawner | H6 | 11 | 10 | **NO OWNER**  | Egypt 9, China 2 |
| 16 | urnstone (IUrnstone) | H7 | 10 | 4 | native per-object skip (planned) | Twinbrook 5, Sunset Valley 1, China 1, Egypt 1, Bridgeport 1, AppaloosaPlains 1 |
| 17 | houseboat hull | H7 | 10 | 0 | lever 2 (houseboats, §44) | IslaParadiso 10 |
| 18 | pin class StereoCommunity | H3 | 7 | 3 | **NO OWNER**  | Sims University 5, IslaParadiso 2 |
| 19 | class TreasureChestEP10 | ? | 6 | 6 | **NO OWNER**  | IslaParadiso 6 |
| 20 | venue purchasable flag unknown | - | 6 | 6 | lever 1 (venues, §43) once the type is classed | AppaloosaPlains 2, Moonlight Falls 2, Sims University 2 |
| 21 | pin class Crib | H3 | 4 | 4 | **NO OWNER**  | Sunset Valley 2, France 1, AppaloosaPlains 1 |
| 22 | houseboat lot | H7 | 4 | 4 | lever 2 (houseboats, §44) | IslaParadiso 4 |
| 23 | pin class HorseJump | H3 | 2 | 0 | **NO OWNER**  | AppaloosaPlains 2 |
| 24 | pin class BuffetTable | H3 | 2 | 0 | **NO OWNER**  | AppaloosaPlains 1, Sims University 1 |
| 25 | pin class BuildableShell | H3 | 2 | 0 | **NO OWNER**  | Starlight Shores 1, Sims University 1 |
| 26 | pin class Piano | H3 | 1 | 1 | **NO OWNER**  | Bridgeport 1 |
| 27 | pin class PublicRoomMarker | H3 | 1 | 0 | **NO OWNER**  | Sims University 1 |

## Holder family ranking, after all levers (what is still held; the target list)

| # | holder family | hook | lots held | sole holder | owner | per world |
|--:|---|---|--:|--:|---|---|
| 1 | vehicle | H7 | 169 | 79 | **NO OWNER**  | Starlight Shores 25, Moonlight Falls 25, Sims University 23, Twinbrook 22, Oasis Landing 20, AppaloosaPlains 18, Sunset Valley 17, IslaParadiso 10, Bridgeport 8, Egypt 1 |
| 2 | rabbit hole | H7 | 101 | 69 | native per-object skip (planned) | Twinbrook 15, Sunset Valley 14, Bridgeport 12, Starlight Shores 11, Moonlight Falls 11, IslaParadiso 10, AppaloosaPlains 10, Oasis Landing 8, Sims University 8, China 1, Egypt 1 |
| 3 | tomb room / apartment shell (rule 15) | H8 | 91 | 41 | **NO OWNER**  | Bridgeport 59, Egypt 16, France 8, China 7, Starlight Shores 1 |
| 4 | pin class BikeRack | H3 | 74 | 7 | **NO OWNER**  | Sims University 21, Moonlight Falls 18, Oasis Landing 15, Starlight Shores 8, Sunset Valley 5, Twinbrook 2, AppaloosaPlains 2, Egypt 1, IslaParadiso 1, Bridgeport 1 |
| 5 | venue type not decoded in this record version | - | 49 | 49 | lever 1 (venues, §43) once the type is read | China 15, Sunset Valley 13, Twinbrook 13, France 5, Egypt 3 |
| 6 | role giver (IRoleGiver) | H7 | 48 | 12 | native per-object skip (planned) | Oasis Landing 19, Starlight Shores 9, Bridgeport 7, Sims University 5, France 4, Twinbrook 2, IslaParadiso 1, Moonlight Falls 1 |
| 7 | pin class Crib | H3 | 40 | 21 | **NO OWNER**  | Sunset Valley 7, Twinbrook 5, Moonlight Falls 5, China 4, IslaParadiso 3, Bridgeport 3, AppaloosaPlains 3, GPE8_Future 2, Egypt 2, France 2, Oasis Landing 2, Starlight Shores 2 |
| 8 | lot type not decoded (tool gap) | - | 34 | 34 | **NO OWNER** (scan tool gap) | GPE8_Future 22, SWE7UniversityTest 8, France 2, Egypt 1, Moonlight Falls 1 |
| 9 | urnstone (IUrnstone) | H7 | 31 | 9 | native per-object skip (planned) | Twinbrook 8, AppaloosaPlains 6, Moonlight Falls 4, Sunset Valley 3, IslaParadiso 3, Bridgeport 2, China 1, Egypt 1, France 1, Oasis Landing 1, Starlight Shores 1 |
| 10 | pin class BuildableShell | H3 | 28 | 2 | **NO OWNER**  | Bridgeport 21, Oasis Landing 4, Sims University 2, Starlight Shores 1 |
| 11 | cause-effect spawner (future worlds) | H6 | 26 | 8 | **NO OWNER**  | Oasis Landing 26 |
| 12 | pin class PublicRoomMarker | H3 | 25 | 0 | **NO OWNER**  | Bridgeport 24, Sims University 1 |
| 13 | pin class ElevatorInterior | H3 | 24 | 0 | **NO OWNER**  | Bridgeport 24 |
| 14 | empty lot (nothing to cloud) | - | 23 | 23 | not a holder (nothing to load or unload) | AppaloosaPlains 6, IslaParadiso 4, Bridgeport 4, Starlight Shores 4, Moonlight Falls 3, Sunset Valley 1, Egypt 1 |
| 15 | untagged venue type (kCommercialUndefined) | - | 17 | 17 | **NO OWNER** (lever 1 §43.4 leaves it: EA counts objects) | Moonlight Falls 6, Oasis Landing 4, Bridgeport 4, Starlight Shores 2, Sims University 1 |
| 16 | pin class StereoCommunity | H3 | 15 | 4 | **NO OWNER**  | Sims University 7, Oasis Landing 4, IslaParadiso 2, Bridgeport 2 |
| 17 | pin class HoloGraphicPlantObject | H3 | 14 | 1 | **NO OWNER**  | Oasis Landing 14 |
| 18 | future world residential: descendant home pick | H8 | 13 | 13 | lever 3b (Oasis Landing, §45) | Oasis Landing 11, GPE8_Future 2 |
| 19 | gangway (dock) | H7 | 12 | 8 | lever 2 (houseboats, §44) | IslaParadiso 12 |
| 20 | pin class Piano | H3 | 12 | 2 | **NO OWNER**  | Bridgeport 12 |
| 21 | object list not decoded (tool gap) | - | 11 | 11 | **NO OWNER** (scan tool gap) | SWE7UniversityTest 11 |
| 22 | ObjectSpawner | H6 | 11 | 10 | **NO OWNER**  | Egypt 9, China 2 |
| 23 | pin class TubeElevator | H3 | 10 | 0 | **NO OWNER**  | Oasis Landing 10 |
| 24 | pin class BuffetTable | H3 | 8 | 2 | **NO OWNER**  | Starlight Shores 4, Sunset Valley 1, France 1, AppaloosaPlains 1, Sims University 1 |
| 25 | class TreasureChestEP10 | ? | 6 | 6 | **NO OWNER**  | IslaParadiso 6 |
| 26 | houseboat unit partner (dock/boat count cap) | H7 | 6 | 6 | lever 2 (houseboats, §44) | IslaParadiso 6 |
| 27 | pin class HorseJump | H3 | 6 | 0 | **NO OWNER**  | AppaloosaPlains 6 |
| 28 | class KeystonePanel | ? | 4 | 0 | **NO OWNER**  | Egypt 3, France 1 |
| 29 | houseboat hull | H7 | 4 | 0 | lever 2 (houseboats, §44) | IslaParadiso 4 |
| 30 | purchasable venue type (rule 14) | - | 3 | 3 | lever 1 (venues, §43) | IslaParadiso 3 |
| 31 | class TreasureSpawnPoint | ? | 2 | 0 | **NO OWNER**  | Egypt 2 |
| 32 | class SculptingStation | ? | 2 | 2 | **NO OWNER**  | Twinbrook 2 |
| 33 | class SlidingBookcase | ? | 2 | 0 | **NO OWNER**  | Moonlight Falls 2 |
| 34 | time portal | H8 | 1 | 0 | **NO OWNER**  | Oasis Landing 1 |
| 35 | time statue (future worlds) | H8 | 1 | 0 | **NO OWNER**  | Oasis Landing 1 |
| 36 | pin class ClothingPedestal | H3 | 1 | 0 | **NO OWNER**  | Oasis Landing 1 |
| 37 | class MinorPetBirdLarge | ? | 1 | 0 | **NO OWNER**  | AppaloosaPlains 1 |

## Families with no owner yet (after all levers)

- **vehicle** (H7): 169 lots, 79 sole
- **tomb room / apartment shell (rule 15)** (H8): 91 lots, 41 sole
- **pin class BikeRack** (H3): 74 lots, 7 sole
- **pin class Crib** (H3): 40 lots, 21 sole
- **lot type not decoded (tool gap)** (-): 34 lots, 34 sole (scan tool gap)
- **pin class BuildableShell** (H3): 28 lots, 2 sole
- **cause-effect spawner (future worlds)** (H6): 26 lots, 8 sole
- **pin class PublicRoomMarker** (H3): 25 lots, 0 sole
- **pin class ElevatorInterior** (H3): 24 lots, 0 sole
- **untagged venue type (kCommercialUndefined)** (-): 17 lots, 17 sole (lever 1 §43.4 leaves it: EA counts objects)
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
- **time portal** (H8): 1 lots, 0 sole
- **time statue (future worlds)** (H8): 1 lots, 0 sole
- **pin class ClothingPedestal** (H3): 1 lots, 0 sole
- **class MinorPetBirdLarge** (?): 1 lots, 0 sole

## Planned owners (not built)

- rabbit hole: 101 lots, 69 sole, native per-object skip (planned)
- urnstone (IUrnstone): 31 lots, 9 sole, native per-object skip (planned)
- role giver (IRoleGiver): 48 lots, 12 sole, native per-object skip (planned)

## Rules and caveats

- Household lots of a player save are never cloudable by rule; the world files cannot show them, so they are absent here.
- Hook ids are mapped from the pin names (H7 = rabbit hole / role giver / urnstone / vehicle / houseboat, H6 = spawner, H8 = future-world and tomb markers, H3 = replay-list pin classes) [inferred].
- Lever 2 unit rule is offline: a dock and its houseboat lot are born only whole; pairs are capped by count, not decoded (scan tool shortcut).
- The merge of lever 2 / lever 3 branches was too conflicted in code; only their scan-tool changes were ported (3-way) into this branch. Venue columns come from lever 1, the stub counts from gap F.
