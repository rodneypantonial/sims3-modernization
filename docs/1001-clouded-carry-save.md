# 1001. Clouded carry-save, LAZY (docs/418 §9-10 build)

Status: PARTIAL (pure writer pieces built and selftested; the 0xAB4A06 thunk and the managed re-emit are NOT built, so every deferred lot still pages in at a save). NOT RUN. On `feature/clouded-carry-save-1211` (off dev `feature/far-clouding-1208z-1211`, with `feature/clouded-deferred-catchup-1211`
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

- Script chain found in the wrong place (a component body that looks like one): two chains refuse; a lone false chain when the
  real one is absent cannot happen (every object must have one, I-827-2), census in queue (a) counts -4 refusals.
- Key-table handles differ after replay (I-827-1): a carried object points at the wrong resource. Mitigation: byte-diff of the
  0x05ED1226 resource in the round trip job.
- v2 raw appends tempting as a shortcut: refused, records carry per-save indexes (V-827-8).

## 6. Static review

Diff vs this doc (2026-12-11): pick, stage, T0 and the pure writer pieces match §3 and §7; `ClCarryTabReady` still answers 0 (documented shortcut), so behaviour equals today (page-in at save). Exemption: `CarryExempt` uses `Fixes.HouseholdExempt`, household home and unknown scope (no active household) fail closed; source-checked in tools/selftest/cloudedcarry.

## 7. Writer (v1): what is built, what is left

RE: docs/51 §827 (V-827-1..8). Built (pure, `clouded-carry.inl`, `TestClCarry` / `TestClCarryBuild`):
- `ClCarryRes`: a lot resource from the held .nhd copy (DBPF index walk `ClDbpf` with location, plain or RefPack via `RefpackRef`).
- `ClCarryBuild`: patch table without a full component walk (the record has no per-component sizes, V-827-5): object section found
  at its first held object id + u32 0xA with the count field equal to the held count; group index 12 bytes before it; per object
  exactly one script chain (u32 6, u32 len, bytes, u8, script idx, stack idx) or the lot is refused (page-in).
- `ClCarryKeys`: the lot's 0x05ED1226 key-table resource parsed into handle order, for the replay into arg2 via `0x7D6E40`.
- `ClCarryPatch`: all-or-nothing index patch (unchanged).

Left (next agent; handoff docs/handoff/clouded-carry-save-1211.md):
1. Thunk at 0xAB4A06: `mov eax, thunk` over `8B 06 8B 40 28`; thiscall (ecx = lot, 3 args, `ret 0xC`). Carried lot: patch the cached
   record, `0x7D8290(&key{lotLo, lotHi, 0x4D1A5589, 0}, 1)` (ecx = ctx), `0x4DDAB0([ctx+8], buf, len)` cdecl then
   `and [ctx+0x14], al`, `0x7D7840` (ecx = ctx); replay keys with `0x7D6E40(&key, local)` in handle order. Else jump to vt+0x28.
2. Managed re-emit inside the writer session: the thunk calls ts3fixes (mono invoke, as taskseam.cpp does) which runs
   `PersistWriter.AddObject(held object)` (ScriptCore `LoadSaveManager` writer, live only between Begin/EndSaveObjects; a held
   object has no proxy, so `SaveObject(guid)` would give -1, V-827-7) and `SaveObjectGroup` for the new group index; it returns
   old -> new pairs (old = the held save index, `sCslHeld` key).
3. `ClCarryTabReady` from (1)+(2); then builds, queues (a)-(d) of the handoff.

## 8. v2 design: carry born and re-clouded lots (cached script blobs)

Idea (main 2026-12-11): cache each object's serialized script blob at page-out (what `0x94F280` / `PersistWriter` wrote) and at
save append those raw blobs to the shared script stream (OBJS) with fresh indexes, bypassing `AddObject`.

Static verdict [verified, V-827-8]: **raw appends are not safe.** `PersistWriter.End` (ScriptCore) writes the header (1280, "OBJS",
class count, record count, three offsets), the records, a u32 offset per record, the class table and the resource-key table; no
checksum. Every record carries per-save numbers: object references (global indexes by visit order), class references (compressed
ints into the per-save `PersistedClassDB`), resource-key indexes (`mResKeyToIndexTable`), group and task-state indexes.

Needed for v2:
1. A record walker in the `PersistReader` grammar (ts3fixes or native), plus the old save's class table, key table and
   index -> object map, kept with each cached blob.
2. Relocation at save: classes via `GetPersistedClassRef`, keys via `GetResourceKeyIndex`, object references to live objects by id
   (references to other cached objects through the same old -> new map), group / task-state indexes.
3. An offset-table entry per appended record, written inside `PersistWriter.End` (a ScriptCore hook or MonoPatcher-style patch).
4. Per-lot native record (as v1) plus its key-table resource cached at page-out.
5. References from live objects to a cached object (and back) checked: a live record must not point at an index we have not
   appended yet.

Effort: a re-serializer, not an append. ~2-3 agent days of build (walker ~1 day, relocation + End hook ~1 day, tests ~0.5 day) plus
~4-6 live jobs (round trip byte-diff, mod-off load, 3-day catch-up, census) and 1-2 clean nights. Cheaper alternative to weigh first:
for born / re-clouded lots, rebuild held managed objects from the cached blob with `PersistReader` at save (a read-only dry load,
no world objects) and feed them to `AddObject` as in v1: reuses EA's own serializer for relocation; needs a proof that a
dry-deserialized object can be written without a proxy (static check of `PersistWriter.AddObject` paths).
