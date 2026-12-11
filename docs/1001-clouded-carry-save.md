# 1001. Clouded carry-save, LAZY (docs/418 §9-10 build)

Status: WIP on `feature/clouded-carry-save-1211` (off dev `feature/far-clouding-1208z-1211`, with `feature/clouded-deferred-catchup-1211`
merged in at 35fc5683e). Rodney's decision 2026-12-11: LAZY carry (docs/418 §10.3).

## 1. Goal

At a normal save a clouded lot is not paged in. Its records go into the save unchanged through EA's writer, only the per-save
index fields patched. Catch-up waits for the next page-in after a load, from the lot's own T0 and EA's saved alarm times.

## 2. Scope (v1)

| Lot kind | At a save today | With CarrySave |
|---|---|---|
| Save-load deferred (F, `CL_SLDEF`) | always paged in by the barrier (`CslPageInDeferred`) | **carried** from the held .nhd copy (`lw\clouded\saveload-source.nhd`, docs/370 §10.3) |
| Born (world file) | stays out as a manifest row | unchanged (no managed objects to re-emit: `AddObject` needs the held object) |
| Re-clouded, unchanged | stays out as a keep row | unchanged |
| Re-clouded, changed | paged in (D3) | unchanged (objects disposed at page-out, no managed objects) |
| Household home, selected Sim's lot, unknown scope | never clouded | never carried (`Fixes.HouseholdExempt` checked again) |

Born and re-clouded lots have no managed objects while out, so `PersistWriter.AddObject` cannot give them fresh indexes
[verified: docs/418 §9.4 needs the held object]. Carrying them needs a byte-level re-emit of their script blobs; out of v1.

## 3. Design

1. **Cache.** The F lot's lot resource inside the held .nhd copy: 0 bytes of address space (a ts3native file, never the save).
   Size per lot is logged at the carry (`clouded: carry lot=... bytes=...`, counter 6288 KB).
2. **Writer hook** (docs/418 §9 item 3): at the per-lot write (lot vtable +0x28 in `0xAB49C0`) for a carried lot, the cached
   record is written with the group index and each object's script and stack index patched (`ClCarryPatch`, clouded-carry.inl,
   all-or-nothing). New indexes: ts3fixes `PersistWriter.AddObject` for each held object in the writer session (map old -> new).
3. **Ids.** The F lot's held ids stay reserved: docs/418 §9.1 fill, lane `bugfix/clouded-saveload-reserve-ids-1211` (merge when it
   lands; it covers every F lot, and carried lots stay F).
4. **LAZY catch-up.** The carried lot is saved stale with its alarms at their saved absolute times (the barrier puts parked alarms
   back raw before the write, `CslAlarmBackRaw`). Its next defer row carries its T0 (8th column, `ClCarryStage`, op 5); the next
   load parks its alarms as the deferred-catchup lane does and its page-in replays from that T0, not the new save clock
   (`CloudedCarryCore.LotT0`). T0 = the clock its state froze at: the save clock of the load that first deferred it, kept through
   every carry (it never went live), so N sim days out give N steps.
5. **Fallback.** No cache, a bad patch table, a held task stack, a live object on the lot (touched), a travel save, household or
   unknown scope: the lot pages in in the barrier's settle as today; retried each pass (`kRetries` 2), then refuse
   (`CloudedCarryCore.Refuse`; the refusal itself is `CloudedCore.SaveRefuse` of feature/far-sim-takeover-1211, wired at merge).
6. **Household.** F lots are never household (`DeferListable`); the carry checks `Fixes.HouseholdExempt` again.
7. **Switch.** `[Clouded] CarrySave=1` (ts3native.ini) and `kCloudedCarrySave` (ts3fixes, shortcut `cloudedcarrysave`), ON with
   clouding all ON; the off arm for A/B is `cloudedcarrysave` off.

## 4. Pure parts and tests

- native `ClCarryPatch` / `ClCarryRowT0` / defer row t0 column: `TestClCarry` (clouded-carry-test.h).
- managed `CloudedCarryCore`: tools/selftest/cloudedcarry.

## 5. Pre-mortem

- Patch table wrong (offset off by a field): EA reads an object with a wrong script index; a mod-off load binds the wrong logic.
  Mitigation: the table is checked whole (stack index must be -1, every old index must map), byte-diff gate in queue (a).
- A live object placed on the lot while it is F (spawner, Sim drop): carried bytes would drop it. Mitigation: touched = any live
  object on the lot, then page in.
- T0 lost (mod-off save in between): the row has no t0, T0 = the load's save clock: fewer steps (plausible), never more.

## 6. Static review

(pending)
