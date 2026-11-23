# 336. deadrefdelta: holder index for the deadrefsweep object step (LC-5)

Status 2026-11-23: **built + selftests, queues written and dry-run, NOT RUN.** Package LC-5 of
[docs/333](333-loop-cost-scaling.md) §6. Branch `feature/lc5-reverse-index-1123` off master cd3070f8a. Ledger §590.

## 1. What it does

The deadrefsweep object pass (docs/330, `DrObjectStep`) runs four holder bodies on every world object (~11k on BP / IP / SV)
whenever a Sim was destroyed or a description disposed since the last walk: phase 10 use / reference / routing-reference
lists, phase 11 owner component (`OwnerBody`), phase 12 relationship `ObjectDisposed` handlers (`HandlerBody`), phase 14
cooking handlers (`CookingBody`). 11, 12 and 14 each do a component lookup or a reflection read plus an invocation list per
object, though only a few hundred objects ever hold one [inferred: counter `deadrefdelta_index` measures it].

`deadrefdelta` (default **OFF**, sub-switch of `deadrefcadence`) keeps an index of the objects that hold an owner component, a
`GameObjectRelationship` handler or a `CookingProcess` handler (`HolderIndex<GameObject>` in `DeadRefsCore.cs`). On an
event-driven pass with a seeded index, `DrDeltaStep` runs phase 10 on every object as before and phases 11, 12 and 14 only on
indexed objects. The first pass after a load, the 24 h floor (`kDeadRefObjHours`) and any pass with an unseeded index run the
old `DrObjectStep` on every object and re-seed the index (`BeginSeed`, then every object that holds something is added).

Code: `mods/ts3fixes/src/DeadRefsDelta.cs` (hooks, `DrDeltaStep`, `DrHeld`), wiring in `DeadRefs.cs` (`DeadRefSweepRun`,
`DrObjectStep`, `StartDeadRefSweep`, `DrGiveReward`).

## 2. Index writers [verified decompiled, docs/333 §7.1]

| Holder | Writer hooked | Why that is every writer |
|---|---|---|
| owner component | `GameObject.SetStealActors`, `GameObject.SetRewardGiver` (existing `RewardGiverHook`, plus our `DrGiveReward` repro seed), `ObjectOwnerComponent.ImportContent` | the only `AddComponent<ObjectOwnerComponent>` sites in EA code are in those two methods; import covers lot / household placement and travel |
| relationship handler | `Vehicle.GetNewRelationship`, `MinorPetBirdLarge.GetNewRelationship` | the only creators of `CarRelationship` / `BirdRelationship`; the base ctor is the only `+=` |
| cooking handler | `CookingProcess.AddObjectListeners` (chains with `CookClickListener`'s hook) | the only `+=` of `ObjectClickedOnDestroyed` |

Objects restored from a save carry their holders without a writer: the first pass after a load is a full seed walk.
Objects that stop holding anything are pruned by the delta step (`RemoveComponent`, unsubscribes, our own cleaning).
A hook call while the switch is off adds nothing and unseeds the index (counter `deadrefdelta_unseeded_off`), so the next
pass walks again.

Not covered by a hook: another mod's direct `AddComponent<ObjectOwnerComponent>` or `ObjectDisposed +=`. Those are caught by
the 24 h full walk, as before LC-5; `deadrefdeltaverify` measures how often it happens.

## 3. Exactness and household Sims

The index only chooses which objects the unchanged bodies are run on; it never changes a body or its gone test. An object
outside the index holds no owner component and no relationship or cooking handler (unless a non-hooked writer gave it one),
so every body would return without acting on it. Delta passes therefore remove the same entries as the full walk, household
Sims included. **No household exemption is needed and none is added: results for controlled Sims equal the full walk, and
the full walk's results are the released deadrefsweep's.**

Proof aids:
- `deadrefdeltaverify` (test only, default OFF): on each delta pass every object outside the index is tested with the
  read-only `OwnerGone` / `HandlerGone` / `CookingGone` counts; a hit is logged (`deadrefdelta verify:` line, first 5),
  counted (`deadrefdelta_verify_miss`, must stay 0), indexed, and cleaned, so the verify arm removes what the full walk
  removes even when it finds a miss.
- `tools/selftest/deadrefs`: the pass protocol on a model world (400 rounds): hooked adds, import, save-load (seed walk),
  unhooked removals, Sim destruction, switch toggles; each pass must remove what the full walk removes; without a bypass
  writer verify finds no miss; a bypass holder is missed by a plain delta pass and caught by the 24 h walk; prune and unseed
  cases.

The doc-333 wording was "reverse index Sim -> objects". A Sim-keyed map is not used: the handler body's gone test includes a
decayed relationship (no Sim destroyed, no event) and the cooking test a process that let go of the object, neither keyed by
a Sim, and the owner relink needs the object anyway. The holder set is exact by construction and is already a few hundred
objects instead of ~11k [inferred until the counters run].

## 4. Switches and counters

| Switch | Default | Meaning |
|---|---|---|
| `deadrefdelta` (`kDeadRefDelta`) | OFF | event passes step owner / handler / cooking holders from the index |
| `deadrefdeltaverify` | OFF, test only | objects outside the index checked on each delta pass |

Slots 1671-1679 (registry `fixes-1671`; 1680-1682 reserved): delta passes, indexed objects stepped, index size, hook adds,
prunes, seed walks finished, verify objects checked, verify misses, unseeds by an off-switch hook call. Agent names
`deadrefdelta_passes`, `_stepped`, `_index`, `_adds`, `_prunes`, `_seeds`, `_verify_checked`, `_verify_miss`,
`_unseeded_off`.

## 5. Expected gain [inferred]

Per object on a delta pass: `HasBeenDestroyed`, `UseListGone` and one dictionary lookup, against the full step's 3.65 us
(docs/333 §9.1 puts ~15-25% of it in the two `FieldInfo.GetValue` + invocation lists and part of the dispatch in the three
bodies). Estimate ~1-1.5 us per object, so ~25-30 ms per event pass on an 11k-object world, small in ms/s at 1x. docs/333 §6
scaling case: ~25-30 ms/s at 4x and ~65-80 at 10x, where event passes run every hour. Not cut here: the phase-10 use-list
walk over every object (27 unhooked EA writers), the world snapshot, and the slim use-list walk against a destroyed-Sim set
(docs/333 LC-5 text; left for LC-6 / a later step).

## 6. Builds and queues

- `ts3fixes.package.lc5-reverse-index-1123` (copy `game-copy/ts3fixes.package.lc5delta1`) and
  `ts3agent.package.lc5-reverse-index-1123` (`game-copy/ts3agent.package.lc5delta1`): see `docs/data/builds.json`.
- `tools/harness/queues/lc5-delta-correct-1123.json` (correctness, any machine, ~3 h, 12 jobs): BP smoke, BP / IP / SV
  10 min natural play with delta + verify (household-untouched counters, a seed walk, >= 1 delta pass, verify >= 1000
  objects checked, 0 misses), the eight docs/330 deadref repros with delta + verify.
- `tools/harness/queues/lc5-delta-time-1123.json` (TIMING, needs quiet machine, ~1 h 50 min): smoke, then BP / IP / SV
  25 min in-load ABBA `--ab deadrefdelta`. Each on slice starts unseeded (the off arm adds nothing), so its first pass is a
  seed walk: the on arm understates the gain.
- ON rule (docs/333 §6): correctness PASS + no timing regression + the §5 scaling case.

## 7. Risks

- Natural 10-min runs may see no Sim destroyed after the seed walk: then `deadrefdelta_passes>=1` fails the job as hollow,
  not as wrong (rerun with a longer run or the agent `sweep`).
- Dictionary keys keep destroyed objects referenced until the next full walk (24 h) or a prune; bounded by holder churn.
- Hooks on `SetStealActors`, `ImportContent` and two `GetNewRelationship` are always patched and pass through with the switch
  off (one `ShortcutOn` read per call); `AddObjectListeners` chains with `CookClickListener`'s hook.
