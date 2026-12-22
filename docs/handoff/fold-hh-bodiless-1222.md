# fold-hh-bodiless-1222: household Sim without a body at save time

Status: **design only, no code.** Stopped at the token limit after reading. No switch, counter, selftest or queue exists yet. Nothing was built or run.

Order decided by Rodney (2026-12-22): repair, then reset, and only if both fail refuse the save. Household = household, selected and unknown scope. The longer rule is in `clouding-fold-1221.md`, "Rodney's rule for household Sims in the same case".

## What the fold does today (read in the code at 183504fce0, not run)
- `DsHouseholdSave(true)` (DesimSave.cs) makes a missing member with `Instantiate(home entry point)` and `SetObjectToReset`. This is already the reset step. `UD.HouseholdMake` tries it once per save; a member still missing goes into `hhLost`, and `DsRefuse` refuses with a notice that names the Sim.
- It looks only at claims in `sDs` whose description is in the active household or is the selected Sim.

Holes, where the save is written without the Sim:
1. A far record (`sFt4Desc`) of household scope that `sFt4.Flush` did not rebuild: `DsHouseholdSave` does not get these ids, and `DsDecide` answers `kRsScope`, which `SaveMake` only counts.
2. A claim with no household (`d.Household` null, so unknown scope): also `kRsScope`. Only a read that throws gives `kRsUnsure` and a refusal.
3. A claim with no home lot: `DsHhSkip` is true for `home == null`, the claim answers `kHhNone`, and `HouseholdMake` counts that as fine.
4. A household member without any claim of ours is not looked at.
5. Trip, town move that cannot be stopped, and hold: written even with a Sim lost, because EA ignores a refusal there.

## Planned build
- Core, in UnloadDesimCore.cs: `HouseholdMake` takes two steps, `repair` and `reset`, and asks the claim again after each. Per id the outcome is repaired, reset or lost. A step that throws counts as failed and the next one runs. Each step runs once per save attempt, so there is no loop.
- Repair: `DsMake(d, 1)` (it takes the spot from `FrbAt`; the Instantiate hook gives back stash and car). Reset: the present body of the `DsHouseholdSave` delegate. Check `CreatedSim` between the steps, since a throw in `Instantiate` can leave a body behind.
- Ids: the union of `sDs` and `sFt4Desc`, for holes 1 and 2. A successful make must also end the far record (`sFt4.Drop`), as the `SaveMake` delegate does.
- Refusal: the existing `DsRefuse`. Its text should name what the player can do: go on playing and save again, or go back to the last save.
- `SbRunRedo` can run `DsBeforeSave` twice in one save: count and log an outcome once.
- Log per outcome: `hhbodiless: repaired|reset|REFUSED sim=... why=...`. Switch `hhbodiless`: `[Tunable]` in Instantiator.cs, `ShortcutOn` case in Fixes.cs, `sUhSw` list in FarTake.cs for the read-back. Off = today's behaviour. Counters: `node tools/registry.ts reserve fixes 4` (repaired, reset, refused, errors).
- Selftest: extend the A1 block in `tools/selftest/unloaddesim/UnloadDesimTest.cs` (it pins `HouseholdMake`) with repair OK, repair fails and reset OK, both fail = refused with the name, a second save that heals, and each step at most once per save.
- Repro queue: needs an agent step that takes the body from a test household Sim. No search for an existing one was made.

## Open choices, they can change save data
A. **Safety copy before the reset?** The rule in `clouding-fold-1221.md` says the copy of the old save must have succeeded first; the brief of this lane does not mention it. With it, the first save is refused and copied, and the reset runs at the next save. The copy-only call exists only on `feature/fold-clear-npc-1222` (4fe8bf9d4d, `CnCopy`), so this lane would have to start from there.
B. **Members we never removed (hole 4)?** Known reasons to have no body: boarding school, free vacation, passport trip, death, a placeholder (`UdAway`, `DsHhSkip`). Whether that list is complete is not checked. A missing reason would make a second body or refuse every save.
C. **No home lot (hole 3):** there is no place for a reset body. Refuse, or make the Sim at another lot? A homeless active household may be normal while moving; not checked.
D. **Saves EA does not let us refuse (hole 5):** written with a warning as today, unless decided otherwise.

## Merge note
`feature/fold-clear-npc-1222` changes the same lines of `DsBeforeSave`, `DsDecide`, `DsMake` and `DsRefuse`. Building on top of it avoids that conflict and gives the copy for A.
