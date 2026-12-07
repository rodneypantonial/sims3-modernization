# 385. Far-Sim replaces the unload de-instantiation stub (design only)

2026-12-07. Design only: nothing here is built or run. Branch `import/dalexlol-1207` (Dalexlol PR #977 far stack
imported on `merge/clouded-1207`). Decision: Rodney 2026-12-07, "the farsim should trigger first (de instantiate sim)
before the lot is paged out". Rules it builds on: docs/370 §42 (Sim-blocked unload, the stub), docs/900 (FX-1 far call
surface), docs/340 / 345 / 355 (far-Sim state machine, go-far and go-live), FarSimT4.cs (FS-16, T4 placeholder).

## 1. Short answer

Every unload path already goes through one module, `UnloadDesim.cs`. Its `ClearArea(lot, reason, clouded, out refs)`
decides per Sim and starts the stub (`UdStart`: EA cancel, walk off-screen, EA fade-and-destroy). The swap keeps that
module and its two entry points (`ClearArea`, `BeforeEnter`) and changes one step inside `ClearArea`:

1. For each non-household Sim the stub would touch, ask far-Sim first: `FarSurface.TakeForUnload` (new, FX-1 version 2).
2. Far-Sim de-instantiates the Sim into the far model (SimDescription and household kept, far record written, Sim
   object destroyed with no placeholder on the unloading lot).
3. `ClearArea` answers "may unload" only when far-Sim confirms every Sim it took (`FarSurface.UnloadConfirmed`) and
   every stub fallback has finished. Until then it answers "keep loaded" ("far in flight"), and the scan retries on its
   next pass (once a second today).
4. A Sim far-Sim refuses goes to the stub as today (§5). Household, selected and unknown-scope Sims are never offered to
   far-Sim and never touched; they keep the lot loaded (unchanged stub rule, `UnloadDesimCore.Classify` kKeep).

## 2. Call sites (all through the shared module)

| Path | Call site (on `merge/clouded-1207` 47e887574 + import) | Today | After the swap |
|---|---|---|---|
| Born clouding (live scan of an NPC-home refusal) | `CloudedBorn.cs:1346` -> `UdLive` `UnloadDesim.cs:258` -> `ClearArea(lot, "born", true, ..)` `:264` | stub | far first, stub fallback |
| Born houseboat units | `CloudedHouseboats.cs:96` `HbDesim` -> `UdLive` (by reflection) | stub | same as born |
| Re-cloud | `CloudedRecloud.cs:1031` `ClearArea(lot, "recloud", false, ..)`; `:1032` re-checks "desim in flight" | stub | far first; `:1032` also waits on `UnloadConfirmed` |
| Street cloud (docs/372) | not built; must call `ClearArea(lot, "street", ..)` per lot of the street | - | same |
| Layered tile page-out / Atlas paging (Atlas docs/071) | not built; must call `ClearArea` per lot of the tile | - | same |
| Destination rule (a Sim is made for, or sent home to, a clouded lot) | `BeforeEnter` `UnloadDesim.cs:270`, hooks `:289` Instantiate(Lot), `:295` InstantiateOffScreen, `:303` Instantiate(Vector3), `:315` MakeSimGoHome | pages the lot in | unchanged; also covers far go-live (§4) |
| Per-frame driver | `UdTick` `UnloadDesim.cs:239` from `CloudedBorn.cs:1391` | polls walk-offs | also polls far pendings (timeout §5) |
| World reset | `UdReset` `UnloadDesim.cs:267` from `CloudedBorn.cs:297` | clears stub state | also `FarSurface.UnloadCancelled` for every lot in flight |

The swap is one new private method in `UnloadDesim.cs`, `UdHandOff(Sim s, Lot lot, string reason)`, called in place of
`UdStart(s, lot)` in the `foreach (Sim s in touch)` loop of `ClearArea` (`UnloadDesim.cs` ~line 98), plus the confirm
check next to the existing "desim in flight" count. No caller changes. Future unload paths only call `ClearArea`.

## 3. Interface: FX-1 version 2 additions

FX-1 version 1 (docs/900 §3) has no call that makes a Sim far: `FarParkLot` / `FarReleaseLot` answer "not available",
and FS-7 parks only at its own park point (`FpIdle`, `FarSimPark.cs:126`) on the Sim's own task. Version 2 adds
(owner: Dalexlol, review: us, docs/900 §15 rules: static, never throws, "not available" answer when off):

```csharp
public enum FarTake { NotAvailable = 0, Taken = 1, Pending = 2, Refused = 3 }

// Ask far-Sim to take Sim s off the lot areaLotId before that lot unloads. reason: 1 born, 2 recloud, 3 street, 4 tile.
// Taken  = the Sim object is already gone (T4, no object), its far record holds place and next block.
// Pending = accepted; far-Sim parks and demotes it on its own task within the take window (§5).
// Refused = refuse says why (scope, FsExcl reason, age, career, pregnant, situation, ties, busy); the caller falls back.
public static FarTake TakeForUnload(Sim s, ulong areaLotId, int reason, out int refuse);

// True when no Sim taken for areaLotId still has an object on that lot or a pending take. pending = Sims still in flight.
public static bool UnloadConfirmed(ulong areaLotId, out int pending);

// The unload was dropped (lot stays, switch off, world reset): pending takes for that lot are cancelled; Sims already
// far stay far (normal go-live rules bring them back).
public static void UnloadCancelled(ulong areaLotId);
```

What far-Sim does on `Taken` / `Pending` (inside the far stack, not in the stub module):

- Scope gate first: `ScopeOfSim(s)` must be `Other`. `Household`, `Selected`, `Unknown` -> `Refused` with refuse =
  scope. This repeats the stub's own `UdPlayer` check (a Sim of unknown scope counts as household).
- Forced go-far: the FS-7 park with a new forced reason `unload` (like FS-9's forced `observed`), so GF2/GF3 (safe
  point, unseen) are still met on the Sim's own task, but the record does not wait for the T3 dwell. A seen Sim: the
  caller has already started the stub's walk-off (EA cancel + Go Here off the lot); far-Sim takes it once unseen. It
  never pops a Sim in view (2 s seen-NPC ceiling stays the stub's EA fade).
- Immediate T4 for unload: the FS-16 demote without the dwell (`T4AfterMin`) and **without a placeholder on the
  unloading lot**. The placeholder (P3, `Sim.Placeholder` on the home lot) is itself a lot object; on a lot that is
  paging out it must not exist. The far record keeps the Sim's position and home lot; go-live rebuilds through EA's
  `SimDescription.Instantiate(Vector3)` as Placeholder.Rematerialize does, which passes the destination rule (§4).
- Residents and visitors alike: a resident of the unloading lot becomes a far resident of a clouded home (docs/900 §16
  row "May the Sims who live on a clouded lot be far"); a visitor's far record takes its next block (home, work, venue).
- Never writes far state into the .sims3: the FS-7 / FS-16 save flush rebuilds every far Sim before EA's save
  (`DisposeSpread.cs` save hook: `FpSaveFlush`, `FarSaveFlush` after the clouded page-ins). A far Sim whose home is
  clouded rebuilds after the page-in step of that save hook (order already fixed in the import: page-ins, then far
  flush, then EA's save).

## 4. Go-live (the reverse direction)

- A far Sim whose next block is on a clouded lot: far-Sim rebuilds it with `SimDescription.Instantiate(Vector3)` /
  `Instantiate(Lot)`; the stub's `UdDescHook` (`UnloadDesim.cs:285-308`) runs `BeforeEnter` first and pages the lot in
  synchronously. Nothing new is needed for T4 Sims.
- An FS-7 parked Sim (hidden object, T3) is restored by unhide, not by instantiation, so it does not pass the hooks. Rule:
  `TakeForUnload` never leaves a T3-parked Sim on the unloading lot (it ends in T4 or is refused). FS-7's restore
  (`FpRestore`, `FarSimPark.cs:306`) asserts that the Sim's `LotCurrent` is not clouded (count + log, must be 0).

## 5. Fallback when far-Sim refuses or is late

| Answer | Stub action | Lot |
|---|---|---|
| `NotAvailable` (switch off, surface v1, far stack off) | today's stub for every Sim (`UdStart`) | as today |
| `Refused` (FsExcl reasons, elders, teens and younger, Medical / LawEnforcement careers, pregnant, in a situation or service, carried / carrying, role Sims) | `UdStart` for that Sim: EA cancel, walk-off if seen, EA fade-and-destroy once unseen; SimDescription and household kept | unloads after the fade, as today |
| `Refused` with refuse = scope (household, selected, unknown) | never touched; `ClearArea` already classed it kKeep | stays loaded |
| `Pending` longer than the take window (proposal: 3 sim-minutes, or 2 s real while seen) | `FarSurface.UnloadCancelled` for that Sim's take, then `UdStart` | unloads after the fade |
| Error / throw inside the far side | counted, treated as `Refused` | as `Refused` |

So the stub stays as the fallback, never as a second path that races far-Sim: one Sim is either taken by far-Sim or
handed to the stub, never both (`UdHandOff` records which, keyed by Sim id).

## 6. Switches and order of turning on

- New ts3fixes switch `unloaddesimfar` (default off): `UdHandOff` asks far-Sim only when `unloaddesimfar`,
  `unloaddesim`, `farsimt3`, `farhold`, `farsimt4` and `[Far] Surface=1` are all on; otherwise it is the stub.
- FS-16 (`farsimt4`) is pending the RX-9 sign-off (docs/922 draft, PR #978). Until signed, `unloaddesimfar` stays off
  and the stub serves every path.
- Counters: reserve a ts3fixes block for `UdHandOff` (takes taken / pending / refused by reason / timeouts to stub /
  confirms / must-be-0: a household Sim offered, a T3 Sim left on a clouded lot, both far and stub on one Sim).
- Tests (when built): the docs/370 §42 desim repros rerun with `unloaddesimfar=1`, plus three new forced repros: a
  visitor taken far and back on page-in; a resident taken far with its home clouded, rebuilt on page-in at its spot; a
  refused elder falls back to the stub fade. Household / selected Sims on the lot: lot stays loaded (logForbid on any
  touch).

## 7. Open questions for Dalexlol (FX-1 owner)

1. The forced `unload` reason in FS-7 and the no-placeholder T4 for a clouded home: one package or two?
2. The take window: 3 sim-minutes is a proposal; his FS-11 GoFarOpsPerFrame budget decides how many takes per frame.
3. Version bump: FX-1 surface version 2 with `TakeForUnload`, `UnloadConfirmed`, `UnloadCancelled`; version 1 callers
   keep working (the stub reads `Version()` and falls back below 2).
