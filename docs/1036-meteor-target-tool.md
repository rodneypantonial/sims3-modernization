# 1036. Test-only meteor on a chosen lot (design)

2026-12-19. Design only: nothing built, nothing run in game. Needed for `kCloudedMeteorSkip` (docs/380 S6): `laned-meteor-sv`
was dropped (docs/403 §9.6 on `duet/laned-catchup-1219`) because the forced call could hit the household's lot.
[V] = read in the decompiled Steam 1.67 scripts or in our source at 1990709c5c / 40118c0351. [I] = inferred, docs/51 §869.
EA 1.69 was not compared. MS = `MeteorShower.cs`, MT = `Meteor.cs` (both `Sims3.Gameplay.Objects.Miscellaneous`).

## 1. Result

- Feasible, with one new handler in the test-only `ts3agent` package. Nothing goes into `ts3fixes`.
- **The switch changes which lot is drawn, not the impact.** Our hook replaces `MeteorShower.SpawnMeteorShowerOnRandomLot`
  (`CloudedSpawnerSweep.cs:38`, `:146`) [V]. Calling `TriggerMeteorShowerEvent(position)` directly, as the docs/403 TODO
  `meteor-lot` proposes, never enters the hook: such a test is hollow for this switch.
- So the tool narrows the *candidates* of the draw (one safe loaded lot plus born decoy lots) and lets EA's entry point, our
  hook and EA's random pick run.

## 2. Natural meteor shower (EP11)

1. **Schedule** [V]: `CauseEffectService.cs:663` starts the timer only in the dystopia world state; any other state removes it.
   A global repeating alarm (15 sim min) rolls a 1 % chance (MS:640, :654).
2. **Target** [V]: 45 % a random active-household Sim's position (MS:679, not hooked by us); otherwise `LotManager.SelectRandomLot`
   with no filter (MS:669). That pick excludes only the world lot (`LotManager.cs:2738`), so it **can** return the household's
   lot: this settles the inferred half of PR #3 answer B2. Then a random outside spot on the lot.
3. **Placement** [V] (MS:610): needs EP11. A jig looks for a good location near the spot, streets, sidewalks and bridges allowed,
   refusing sea, pond and any spot with an `ICannotBeDestroyedByMeteor` object within the crater radius (MT:703). No spot: no
   meteor, silently. The final spot can be off the drawn lot [I-1036-1].
4. **Warning** [V]: a `MeteorShower` object with a growing shadow is created, game speed is set to normal, and alarms start. The
   broadcaster sends Sims to watch it or run away. Every 3-6 sim min lightning hits a random spot in the blast zone and burns a
   tile (MS:357). At 20 min Sims in the crater radius lose their queue; at 30 min the fall effect plays; at 33 min it hits.
5. **Impact** [V] (MS:410), outdoor things only:
   - 3.5 m: non-alien Sims are moved to a spot nearby.
   - 15 m: child-or-older Sims get the Singed buff and outfit (not aliens, ghosts, dying Sims, the Grim Reaper). **No deaths**: only
     the EP2 `Meteor` kills (MT:469). Repairable objects not in use break; objects that can char are charred. None is deleted.
   - One large rock, a 3x3 burnt patch, leaves and puddles cleared; 1-4 small and 1-4 medium rocks.
   - 5-10 fire attempts, but `FireManager.AddFire` (`FireManager.cs:160`) refuses a lot the active household does not own unless
     a fire emergency already runs there. **On a safe target no fire is expected**; never use fire as evidence.
   - Random spots come from a 15 m half-width square, so up to 21.3 m diagonally, before placement moves them.
6. **Cancel** [V]: no check between creation and impact re-tests the target. Destroying the object removes its alarms (MS:274).
   `TemporaryDisableMeteorShower` stops only future random ones.

## 3. Entry points compared

| Entry | Explicit target | Enters our hook | Verdict |
|---|---|---|---|
| `TriggerMeteorShowerEvent(Vector3)` | yes | **no** | hollow for the switch; fine for testing the impact only |
| `SpawnMeteorShowerOnRandomLot()` | no | yes | unsafe alone |
| `CloudedSpawnerCheck meteor` (existing op) | no | yes | same as above, and its `ok` also covers "no born lots" |
| the same call with a narrowed `SelectRandomLot` | candidate set | yes | **use this** |

Existing commands are not enough. `reflect_call` has no literal for a `Vector3` (only a path that resolves to one,
`ReflectHandlers.cs:401`) [V], and no field holds the target or a filter. Swapping `LotManager.sLots` for a short list is
rejected: every other reader would see it.

## 4. Handler

```
meteor_lot { "op": "pick" }                                  read-only: target and decoys, or "hollow: <reason>"
meteor_lot { "op": "fire", "lot": "0x<16 hex>", "decoys": 8 }   checks again, narrows, fires once, starts the guard
meteor_lot { "op": "status" }                                state, positions, reason, evidence
meteor_lot { "op": "abort" }                                 destroys our meteor
```

`fire`, in one call on the sim thread:

1. Run the §5 checks. Read counter 6014. Snapshot the existing `MeteorShower` object ids; refuse if there is any.
2. Arm the filter. `LotManager.SelectRandomLot` is replaced once, at agent load, with the agent's `SwapMethod`
   (`PatchHandlers.cs`). The replacement does the same pick: not the world lot, caller's predicate, uniform draw. When armed it
   also requires the lot to be in {target} + decoys. Disarmed, it behaves as EA's. Whether a swap reaches every caller is
   [I-1036-2]; step 3 proves it each time.
3. Probe: draw 50 times with no predicate. Any lot outside the set: disarm, answer `hollow: filter not live`. No side effect.
4. Call `MeteorShower.SpawnMeteorShowerOnRandomLot()`, and disarm in `finally`.
5. Find the one new `MeteorShower`. None: `hollow: no valid spot`. Not on the target lot, or §5 fails at its real position:
   destroy it at once. The first lightning is at least 3 sim min away, so nothing was touched yet.

Decoys are born (clouded) lots. With the switch on the hook must draw the target. With the switch off, or a broken predicate,
the draw hits a decoy with chance 8/9, so the test can fail. The decoy meteor is destroyed in step 5; a drawn decoy is the FAIL
evidence and must be reported before the abort. Decoys must also pass the §5 household rules.

### What the forced path skips

Only the dystopia timer, the 1 % roll, the 45/55 branch, and the part of EA's draw outside the candidate set. Hook, predicate,
counter, log line, random spot, placement, warning and impact are the natural code. Outside dystopia `IsDystopiaWorld` changes
only rock value and the thunder sound [V]. If a guard aborts, the impact is skipped and the run is not a full pass.

## 5. Safety

Fail closed: an unreadable value counts as unsafe.

- **Target lot:** loaded (not born, not in page-in or re-cloud), not the world lot, no household, not owned by the active
  household, not its home, not the active lot, not a houseboat, dormitory or apartment lot, no fire emergency, no Sim on it.
- **Distance:** no household, selected or unknown-scope Sim, and no household home or owned lot edge, within 40 m of the meteor's real
  position (21.3 m plus a margin for placement shift; the margin is [I-1036-1]). Adjacent lots that touch this circle must meet the same
  household rules. Any Sim at all within 40 m also refuses the pick.
- **Guard:** check once per sim minute from creation, and every tick from minute 29 (the fall effect) to the impact at 33.
  The meteor's own `mHasImpacted` ends the guard. Stop at normal speed; never fast-forward this window.
- **Abort** when a Sim of those scopes enters the circle, the active household or lot changes, the lot starts to re-cloud, a save or
  travel starts, or the guard misses a check: remove the shadow, `RemoveFromWorld`, `Destroy`, the order EA uses (MS:712, :536).
  Lightning burns made before that stay.
- A passing non-household Sim after the fire does not abort: it is reported, and can only be moved or singed.
- **Never call `DisposeMeteorShowerRocks` for cleanup:** it clears rocks, fires and burnt tiles in the whole world.

**Saves:** the meteor's alarms are always-persisted and the object is saved, so a save in the window keeps a live meteor without
our guard. After impact, rocks, burnt tiles, broken and charred objects and Singed buffs persist [V for alarms and flags,
I-1036-3 for the rest]. Use a throwaway new game, do not save, quit to the menu at the end.

## 6. Repro state and verdict

Start from the dropped `laned-meteor-sv` (commit e546e59a5f): game 1 marks, game 2 loads with the fill on hold. Needed: EP11, the
switch on, at least one born decoy **and** one safe loaded target. If `pick` finds none the run is HOLLOW, never retried on a looser rule.

| Check | Missing or wrong |
|---|---|
| `pick` gives target and at least 1 decoy; probe in the set | HOLLOW |
| counter 6014 rises by exactly 1 and `meteor draw loaded-only lot=` names **the target** | no line or no rise: FAIL with the switch read back as on, else HOLLOW |
| drawn lot is a decoy | **FAIL** (the bug) |
| new `MeteorShower` on the target lot | none, or shifted off the lot: HOLLOW |
| after 33 sim min: `mHasImpacted` seen true by the guard **and** a new uncollected `SpaceRockLarge` within 15 m that was not there before | HOLLOW (aborted or not landed) |

Counter 6014 and the log line prove the draw only, not a landing. The draw line is written before placement, so it is not enough alone.
An off arm (switch off, same set, up to 5 fires, each aborted at once) should draw a decoy; that shows the test can fail.
If only the switch matters, the run may stop after the draw and abort: `op fire` with `"impact": false`. Say so in the repro's note.

## 7. For the builder

Self-checks without the game: candidate filter (on, off, broken predicate), distance rule at 39.9 and 40.1 m, guard timing, and each verdict
row. Keep the handler out of `ts3fixes` and add a package check that `meteor_lot` is in no release file. PR #3 was read up to
7865615052 (2026-12-19 10:45 UTC): nobody had claimed or built this tool; Duet listed it as a TODO.

## 8. Build status and handoff (2026-12-19, WIP, nothing run in game)

Built: `mods/ts3agent/src/plugin/MeteorTargetCore.cs` (all constants and pure rules: margin 40 m, guard from minute 29, impact 33, deadline 36,
decoys 8, probe 50 draws, verdict table) and `Handlers/MeteorLotHandlers.cs` (`meteor_lot` pick|fire|status|abort, registered in
`HarnessHandlers.cs`, precondition row in `docs/data/gameplay-preconditions.csv`). The agent package compiles
(`TS3_REF_DIR=<main>/game-copy/assemblies TS3_BUILD_DIR=<scratch> node tools/harness/build-agent.ts`). The draw is narrowed by a swap of
`LotManager.SelectRandomLot` made only inside `fire` and restored in `finally` (with the switch field), the probe proves it is live.
Extra over the design: `fire {switch: "off"}` sets `Ts3Fixes.Instantiator.kCloudedMeteorSkip` false for that call only (off arm).
Bound at run time through reflection on `Ts3Fixes.Fixes`: `CbIndex`, `HpClouded`, `PatchCounters` (a missing one refuses).

Still to do (fresh agent): (1) repro `meteor-lot-sv` in `tools/harness/repros.json` before the `sweep-*` block, keep line endings: steps 0-9 of
`laned-meteor-sv` (commit 637d2d6325), then `meteor_lot pick` (HOLLOW if hollow), `fire` switch on (log_match `meteor draw loaded-only lot=`
= target, counter +1), guard wait via `status` until state done (<= 40 sim min at normal speed), `fire` off arm up to 5 times with
`impact:false` (decoy drawn = PASS). (2) queue `meteor-lot-1219` (copy the `laned-svb-1219` job, `gateBranch`), dry-run, `regexCases`.
(3) selftest for `MeteorTargetCore` (model: `tools/selftest/stoverepeat/StoveRepeatTest.cs` + `tools/harness/stove-repeat-core.ts`;
cases: margin 39.9/40.1, filter on/off, guard cadence, each verdict row) and a check that `meteor_lot` is in no release file.
(4) register `agent.meteor-lot-1219` in `docs/data/builds.json` (no repin), test-audit, `node tools/selftest-all.ts`, gate-check
(base: the Duet clouding set `rc1219d-fold-1219-steam167`), PLAN.md and ledger lines. (5) Re-check against the REA read.
Open risk: the SelectRandomLot swap may not reach callers already compiled; the probe turns that into HOLLOW, not a false pass.
