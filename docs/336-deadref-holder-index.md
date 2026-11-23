# 336. deadrefdelta + deadrefslimuse: holder index for the deadrefsweep object step (LC-5)

Status 2026-11-23: **built + selftests, queues written and dry-run, NOT RUN.** Package LC-5 of
[docs/333](333-loop-cost-scaling.md) §6, full scope: the hybrid index and the slim use-list walk. Branch
`feature/lc5-reverse-index-1123` off master cd3070f8a. Ledger §590 (first build) and §592 (hybrid + slim + leaks).
History: build 1 (8fe5d7047, `lc5delta1`) indexed all holders in one set; build 2 (this text, `lc5delta2`) keys them by
what dies and adds the slim use walk.

## 1. What it does

The deadrefsweep object pass (docs/330, `DrObjectStep`) runs four holder bodies on every world object (~11k on BP / IP / SV)
whenever a Sim was destroyed or a description disposed since the last walk: phase 10 use / reference / routing-reference
lists, phase 11 owner component (`OwnerBody`), phase 12 relationship `ObjectDisposed` handlers (`HandlerBody`), phase 14
cooking handlers (`CookingBody`).

`deadrefdelta` (default **OFF**, sub-switch of `deadrefcadence`) keeps a hybrid index (`DeltaIndex` in `DeadRefsCore.cs`):

| Part | Key | Stepped when | Members |
|---|---|---|---|
| by Sim | owner / thief Sim `ObjectId` | `kSimDestroyed` names that Sim | objects whose owner component names it |
| by description | `SimDescriptionId` | `kSimDescriptionDisposed` names it, or one of its relationships decays (`GameObjectRelationship.RemoveRelationship`, hooked) | objects with a relationship handler of that description |
| unkeyed | - | every delta pass | objects with a cooking handler (a process lets go of the object through 6 unhooked field writes), holders whose entry was already gone when noted (owner Sim already destroyed, relationship already gone) |
| use (with `deadrefslimuse`) | - | every delta pass | objects with a non-empty use, reference or routing-reference list |

On an event-driven pass with a seeded index (`DeadRefsCore.UseIndex`), `DrDeltaBegin` takes the marked keys and the unkeyed set
(`TakeHolders`), and the use set (`TakeUse`). `DrDeltaStep` runs phases 11, 12, 14 only on the taken holders, phase 10 on the
use set (on every object when `deadrefslimuse` is off), and notes again what each stepped object still holds. With
`deadrefslimuse` on, the pass builds its item list from the taken ids only (`DrDeltaItems`); otherwise it walks the snapshot.
The first pass after a load, the 24 h floor (`kDeadRefObjHours`), any pass with an unseeded index and a change of the slim
setting walk every object with the old `DrObjectStep` and re-seed (`BeginSeed` ... `EndSeed`; marks made during the walk stay).

`deadrefslimuse` (default **OFF**, needs `deadrefdelta`) is a sub-switch so the slim use walk can be A/B'd and switched off
alone if its unhooked writers matter (§3).

Code: `mods/ts3fixes/src/DeadRefsDelta.cs`, wiring in `DeadRefs.cs` (`DeadRefSweepRun`, `DrObjectStep`, `StartDeadRefSweep`,
the two event listeners, `DrGiveReward`).

## 2. Index writers [verified decompiled]

| Holder | Writer hooked | Why that is every writer |
|---|---|---|
| owner component | `GameObject.SetStealActors`, `GameObject.SetRewardGiver` (existing `RewardGiverHook`, plus our `DrGiveReward` repro seed), `ObjectOwnerComponent.ImportContent` | the only `AddComponent<ObjectOwnerComponent>` sites are in those two methods; `ObjectStolen` is called only from `SetStealActors`; import covers lot / household placement and travel; the relink in `OwnerBody` is re-noted by the step |
| relationship handler | `Vehicle.GetNewRelationship`, `MinorPetBirdLarge.GetNewRelationship`; decay: `GameObjectRelationship.RemoveRelationship` (the `CarRelationship` override calls base) | the only creators of `CarRelationship` / `BirdRelationship` (the base ctor is the only `+=`); the other list removals are `SimDescription` load fixup (a load re-seeds) and the object's own disposed handler (the object is gone) |
| cooking handler | `CookingProcess.AddObjectListeners` (chains with `CookClickListener`'s hook) | the only `+=` of `ObjectClickedOnDestroyed`; letting go is unhooked, so these objects stay unkeyed |
| use lists | `GameObject.AddToUseList` (chains with `BSlUseHook`; overrides that call base reach it), `ServingContainer.AddToUseList` (adds without base, along the stacking slot), `AddToReferenceList`, `AddToRoutingReferenceList` | not every writer: ~17 other direct `ActorsUsingMe.Add` sites (philosopher stone, picnic blanket, MP3 player, Bonehilda coffin, gnubb, shuffleboard, terrarium, subway, chicken coop, FV register, ice cream maker x2, lemonade stand x3, playpen, teppanyaki) |

Objects restored from a save carry their holders without a writer: the first pass after a load is a full seed walk. Events:
`kSimDestroyed` is sent with the Sim as target (`Sim.cs:54808`), `kSimDescriptionDisposed` as a `SimDescriptionEvent`
(`SimDescription.cs:4040`); both listeners already exist (docs/330) and now also mark the index. A hook call with a switch off
resets the index (the write is lost to it), so the next pass walks.

## 3. Exactness and household Sims

The index only chooses which objects the unchanged bodies run on; no body or gone test changes. For the holders (phases 11, 12,
14) every way an object can come to hold a gone entry is covered: a Sim destroyed (by-Sim key, event), a description disposed
or a relationship decayed (by-desc key, event or hook), a cooking process letting go (unkeyed, every pass), anything already
gone when noted (unkeyed). So delta passes remove the same entries as the full walk, household Sims included. **No household
exemption is needed and none is added: results for controlled Sims equal the full walk, and the full walk's results are the
released deadrefsweep's.** The remaining gaps are events EA drops (`EventTracker` null, an exception before the send) and
other mods' writers; the 24 h walk takes those, as before LC-5, and verify counts them.

`deadrefslimuse` is not exact on its own: entries written by the ~17 unhooked EA sites (§2) are cleaned by the next full walk
(24 h floor, next load) instead of the next event pass. That is still at least what vanilla does (EA never cleans them).
Verify reports them as `deadrefdelta_verify_use_miss`; if they show up, either hook the busiest sites or keep
`deadrefslimuse` off (`deadrefdelta` alone is exact).

Proof aids:
- `deadrefdeltaverify` (test only, default OFF): a delta pass walks every object; an object the delta pass would skip is tested
  with the read-only `UseListGone` / `OwnerGone` / `HandlerGone` / `CookingGone` counts first; a hit is logged (first 5),
  counted (`_verify_miss` holders, must stay 0; `_verify_use_miss` use lists), and cleaned, so the verify arm removes what the
  full walk removes. Indexed objects the snapshot does not hold are counted (`_verify_outside_snapshot`).
- `tools/selftest/deadrefs`: unit cases (add, duplicates, Sim destroyed with 0 / many holders, relink, description disposed or
  decayed, prune, load reset, a mark during the seed walk, both caps) and a model world (300 rounds): owner / thief with
  relink, relationships with decay and dispose, cooking going stale without a hook, use lists, hooked and unhooked writers,
  object destruction, reloads, switch toggles. After every pass each live object must equal what the full walk leaves
  (compared state by state); without a bypass writer verify finds no miss.

## 4. Memory: no leaks

- **No strong references.** Keys and members are ids (`ObjectId.Value`, `SimDescriptionId`); the index never keeps a Sim,
  description or object alive. The per-pass dictionaries (`sDrHolders`, `sDrUseTaken`, `sDrVerifyLeft`) are dropped at the
  end of phase 10 and when a pass stops.
- **Removal.** A destroyed Sim's or disposed description's key is removed when its pass takes it; the unkeyed and use sets are
  emptied by every delta pass and refilled only from live objects that still hold something; every delta pass prunes ids of
  dead objects from all four sets first (`Prune`, one `GameObject.GetObject` per entry). A holder that lets go is dropped
  when stepped.
- **Reset.** Every world load (`StartDeadRefSweep`, which travel and quit-to-another-save pass through) empties the index;
  a seed walk starts from empty; a switch turned off resets it.
- **Bounds.** More than `kPendingMax` (4096) marks, or more entries than 2 x live objects + 1024, reset the index (the next
  pass walks every object). Entries under a live Sim's key that an object no longer holds (an owner changed by a hooked
  writer) stay until that Sim dies, a reset, or the 24 h re-seed; the cap bounds them.
- **Checks.** Counters: entries now and high-water (`_index`, `_high_entries`, `_high_use`), per part (`_by_sim`, `_by_desc`,
  `_unkeyed`, `_use_set`), pruned ids, resets at load, overflow resets. Verify adds `_verify_stale` (entries naming a dead
  object right after the prune, must stay 0) and `_verify_over_live` (passes with more entries than the snapshot has objects,
  must stay 0). Selftest: destroy-heavy churn (20k ops) keeps the index under 4 x live objects with no stale entry after any
  pass; 50 load / quit cycles leave 0 entries.

## 5. Switches and counters

| Switch | Default | Meaning |
|---|---|---|
| `deadrefdelta` (`kDeadRefDelta`) | OFF | event passes step owner / handler / cooking holders from the hybrid index |
| `deadrefslimuse` (`kDeadRefSlimUse`) | OFF | delta passes walk only the use set (needs `deadrefdelta`) |
| `deadrefdeltaverify` | OFF, test only | delta passes walk every object and compare |

Slots 1671-1698 (registry `fixes-1671`, `fixes-1683`; list in the `DeadRefsDelta.cs` header). Agent names `deadrefdelta_*`.

## 6. Per-pass work and expected gain [inferred until the counters run]

| | Full step (released) | Build 1 (`lc5delta1`) | Build 2 (`lc5delta2`) |
|---|---|---|---|
| holder objects checked per event pass | every object, ~11k | every holder object (owner components + relationship + cooking; hundreds, `_index`) | per destroyed Sim: the objects it owns or stole (typically 0-3); per disposed / decayed description: its car or bird objects (0-2); plus the unkeyed set (appliances with cooking listeners, a few to tens) |
| objects walked by phase 10 | ~11k | ~11k | the use set: objects with a Sim in a use / reference / routing list (~1-3 per active Sim, ~100-300 on BP / IP / SV), plus the taken holders |
| per object | 3.65 us (docs/333 §9.1) | ~1-1.5 us (use list + lookup) | ~2-3 us on the few stepped objects; one `GetObject` per indexed id for the prune |

So a delta pass drops from ~40 ms (11k x 3.65 us) to roughly 1 ms on today's worlds, and it grows with the Sims that die and
the Sims using objects, not with world content. docs/333 §6 scaling case: ~25-30 ms/s at 4x and ~65-80 at 10x for "p10 to a
slim walk"; build 2 removes the slim walk's own linear term too, leaving the world snapshot (still built for phases 5-9) and
the 24 h walk. Measured by `_from_keys`, `_from_unkeyed`, `_slim_walked` / `_slim_passes` and the phase-10 ms per pass.

## 7. Builds and queues

- `ts3fixes.package.lc5-reverse-index-1123b` (copy `game-copy/ts3fixes.package.lc5delta2`) and
  `ts3agent.package.lc5-reverse-index-1123b` (`game-copy/ts3agent.package.lc5delta2`): see `docs/data/builds.json`. Build 1
  (`lc5delta1`) stays registered for reference.
- `tools/harness/queues/lc5-delta-correct-1123.json` (correctness, any machine, ~3 h 15 min, 13 jobs): BP smoke; BP / IP / SV
  10 min natural play with all three on (household-untouched counters, a seed walk, >= 1 delta pass, verify >= 1000 objects,
  0 holder misses, leak gates `_verify_stale<=0`, `_verify_over_live<=0`, `_overflows<=0`, `_resets>=1`); BP 10 min without
  verify (the real slim path, `_slim_passes>=1`); the eight docs/330 deadref repros with all three on
  (`bp-deadrefs-check` saves and reloads in one session: `_resets>=2` shows the index reset at the reload).
- `tools/harness/queues/lc5-delta-time-1123.json` (TIMING, needs quiet machine, ~1 h 50 min): smoke, then BP / IP / SV 25 min
  in-load ABBA `--ab deadrefdelta` with `deadrefslimuse` on in both arms. Each on slice starts unseeded (the off arm resets the
  index), so its first pass is a seed walk: the on arm understates the gain.
- ON rule (docs/333 §6): correctness PASS + no timing regression + the §6 scaling case. Decide `deadrefslimuse` on the
  `_verify_use_miss` count.

## 8. Risks

- Natural 10-min runs may see no Sim destroyed after the seed walk: `deadrefdelta_passes>=1` then fails the job as hollow, not
  as wrong (rerun longer or with the agent `sweep`).
- Unhooked use-list writers (§3) delay those cleanups to the 24 h walk with `deadrefslimuse` on.
- Ten hooks are always patched and pass through with the switches off (one `ShortcutOn` read per call, and none while the
  index is unseeded). `AddToUseList` and `AddObjectListeners` chain with existing hooks.
- Index entries for objects outside `GetObjects<GameObject>` would be stepped by the slim path but not by the full walk;
  verify counts them (`_verify_outside_snapshot`) [inferred: the snapshot holds every script object, out-of-world ones too,
  since the docs/519 repro jigs made out of world are cleaned by the full walk].
